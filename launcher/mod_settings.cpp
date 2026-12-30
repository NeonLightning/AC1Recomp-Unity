#ifndef NOMINMAX
#define NOMINMAX
#endif
#include "mod_settings.hpp"
#include "../psxrecomp/runtime/include/internal_resolution.h"
#include "../psxrecomp/recompiler/lib/toml11/toml.hpp"
#include "../psxrecomp/runtime/include/atomic_file_write.h"
#include <algorithm>
#include <cstdio>


#include <fstream>
#include <sstream>
#include <limits>
#include <stdexcept>

namespace MasterRoster {
namespace fs = std::filesystem;
namespace {
struct Span { size_t first, count; };

std::string source(const fs::path& path) {
    std::ifstream file(path, std::ios::binary | std::ios::ate);
    file.exceptions(std::ios::failbit | std::ios::badbit);
    const auto size = file.tellg();
    if (size <= 0) throw std::runtime_error("empty game config");
    std::string bytes(static_cast<size_t>(size), '\0');
    file.seekg(0);
    file.read(bytes.data(), static_cast<std::streamsize>(bytes.size()));
    return bytes;
}

Span span(const toml::value& value, const std::string& bytes) {
    const auto loc = value.location();
    size_t i = 0;
    for (size_t line = 1; line < loc.line(); ++line) {
        i = bytes.find('\n', i);
        if (i == std::string::npos) throw std::runtime_error("invalid source line");
        ++i;
    }
    if (!loc.line() || !loc.column() || loc.column() - 1 > bytes.size() - i)
        throw std::runtime_error("invalid source column");
    i += loc.column() - 1;
    if (loc.region() < 2 || loc.region() > bytes.size() - i)
        throw std::runtime_error("invalid source region");
    return {i, loc.region()};
}

struct Pair {
    std::vector<std::string> paths;
    std::vector<Span> spans;
};

bool plain_path(const std::string& value) {
    // An empty edit is valid for a currently unassigned disc.
    return value.find_first_of("\n\r\0", 0, 3) == std::string::npos;
}

Pair parse(const std::string& bytes) {
    std::istringstream input(bytes);
    const auto doc = toml::parse(input, "game.toml");
    const auto& game = doc.at("game");
    Pair result;
    size_t cursor = 0;
    auto add = [&](const toml::value& row, size_t end) {
        const auto value = toml::get<std::string>(row);
        const Span at = span(row,bytes);
        const auto raw = bytes.substr(at.first,at.count);
        if (at.first < cursor || at.first + at.count > end ||
            (raw.front() != '"' && raw.front() != '\'') || raw.front() != raw.back() ||
            raw.compare(0,3,std::string(3,raw.front())) == 0 ||
            raw.find_first_of("\n\r") != std::string::npos || !plain_path(value))
            throw std::runtime_error("unsupported disc path syntax");
        cursor = at.first + at.count;
        result.paths.push_back(value);
        result.spans.push_back(at);
    };
    // Match config_loader.cpp. An explicit array wins over the legacy scalar.
    if (!game.contains("discs")) {
        add(game.at("disc"), bytes.size());
        return result;
    }
    const auto& array = game.at("discs");
    const auto& rows = array.as_array();
    if (rows.empty() || rows.size() > 2) throw std::runtime_error("unexpected Master disc count");
    const Span list = span(array,bytes);
    const size_t end = list.first + list.count - 1;
    if (bytes[list.first] != '[' || bytes[end] != ']')
        throw std::runtime_error("array range mismatch");
    cursor = list.first + 1;
    for (const auto& row : rows) add(row,end);
    return result;
}
} // namespace

std::vector<std::string> read(const fs::path& path) {
    try { return parse(source(path)).paths; }
    catch (const std::exception&) { return {}; }
}

bool update(const fs::path& path, const std::vector<std::string>& edits) {
    try {
        if (edits.size() != 2) return false;
        const auto file = fs::canonical(path);
        const auto before = source(file);
        const auto list = parse(before);
        if (list.paths.size() != edits.size()) return false;
        std::string after = before;
        for (size_t i = edits.size(); i-- > 0;) {
            if (edits[i] == list.paths[i]) continue;
            if (!plain_path(edits[i])) return false;
            const auto at = list.spans[i];
            after.replace(at.first, at.count, toml::format(toml::value(edits[i]),
                (std::numeric_limits<size_t>::max)()));
        }
        if (after == before) return true;
        if (parse(after).paths != edits || fs::canonical(path) != file || source(file) != before)
            return false;
        return psx::atomic_write_file(file, after);
    } catch (const std::exception&) { return false; }
}
} // namespace MasterRoster

namespace ModSettings {
namespace fs = std::filesystem;

static std::string scalar(const toml::value& v) {
    if (v.is_integer()) return std::to_string(v.as_integer());
    if (v.is_boolean()) return v.as_boolean() ? "true" : "false";
    return toml::get<std::string>(v);
}

static toml::value state(const fs::path& path) {
    if (!fs::exists(path) || fs::file_size(path) == 0) return toml::table{};
    return toml::parse(path.string());
}

static void read_manifest(const fs::path& file, std::vector<ModFeature>& result) {
    const auto doc = toml::parse(file.string());
    for (const auto& entry : doc.at("feature").as_array()) {
        ModFeature f;
        f.directory = file.parent_path();
        f.package_id = scalar(doc.at("id"));
        f.feature_id = scalar(entry.at("id"));
        f.name = toml::find_or<std::string>(entry, "name", scalar(doc.at("name")));
        f.description = toml::find_or<std::string>(entry, "description", "");
        f.enabled = toml::find_or<bool>(entry, "default_enabled", false);
        if (doc.contains("option")) {
            for (const auto& row : doc.at("option").as_array()) {
                if (scalar(row.at("feature")) != f.feature_id) continue;
                ModOption opt;
                opt.id = scalar(row.at("id"));
                opt.label = scalar(row.at("label"));
                opt.description = toml::find_or<std::string>(row, "description", "");
                opt.type = scalar(row.at("type"));
                opt.disabled_by = toml::find_or<std::string>(row, "disabled_by", "");
                opt.minimum = toml::find_or<int>(row, "min", 0);
                opt.maximum = toml::find_or<int>(row, "max", 0);
                opt.initial = opt.value = scalar(row.at("default"));
                if (row.contains("choice")) {
                    for (const auto& c : row.at("choice").as_array())
                        opt.choices.push_back({scalar(c.at("value")), scalar(c.at("label"))});
                }
                f.options.push_back(std::move(opt));
            }
        }
        if (doc.contains("resource")) {
            for (const auto& row : doc.at("resource").as_array()) {
                if (scalar(row.at("feature")) != f.feature_id) continue;
                ModResource resource;
                resource.id = scalar(row.at("id"));
                resource.label = scalar(row.at("label"));
                resource.description = toml::find_or<std::string>(row, "description", "");
                resource.format = scalar(row.at("format"));
                resource.patterns = toml::find_or<std::string>(row, "file_patterns", "");
                f.resources.push_back(std::move(resource));
            }
        }
        result.push_back(std::move(f));
    }
}

static bool matches(const toml::value& row, const ModFeature& f) {
    return scalar(row.at("package_id")) == f.package_id && scalar(row.at("id")) == f.feature_id;
}

std::vector<ModFeature> load(const fs::path& catalog, const fs::path& path) {
    std::vector<ModFeature> features;
    std::error_code ec;
    for (const auto& entry : fs::recursive_directory_iterator(catalog, ec)) {
        if (entry.path().filename() != "manifest.toml" || !entry.is_regular_file(ec)) continue;
        try {
            read_manifest(entry.path(), features);
        } catch (const std::exception& err) {
            std::fprintf(stderr, "Cannot read mod manifest %s: %s\n", entry.path().string().c_str(), err.what());
        }
    }
    std::sort(features.begin(), features.end(),
              [](const ModFeature& a, const ModFeature& b) { return a.name < b.name; });
    try {
        const auto doc = state(path);
        if (doc.contains("feature")) {
            for (const auto& row : doc.at("feature").as_array()) {
                for (auto& f : features) {
                    if (!matches(row, f)) continue;
                    f.enabled = toml::find_or<bool>(row, "enabled", f.enabled);
                    if (row.contains("resources")) {
                        const auto& saved = row.at("resources");
                        for (auto& res : f.resources)
                            if (saved.contains(res.id)) res.path = scalar(saved.at(res.id));
                    }
                    if (row.contains("values")) {
                        for (const auto& [id, value] : row.at("values").as_table())
                            if (auto* opt = f.option(id)) opt->value = scalar(value);
                    }
                }
            }
        }
    } catch (const std::exception& err) {
        std::fprintf(stderr, "Cannot load mod settings: %s\n", err.what());
    }
    // Preserve old IDs in the catalog for compatibility, but never offer a
    // scale beyond the renderer limit. Do not mark older profiles dirty.
    for (auto& f : features) {
        if (f.package_id != "psx.enhancement.internal-resolution") continue;
        auto* opt = f.option("resolution");
        if (!opt) continue;
        auto exceeds_limit = [](const std::string& text) {
            int ir = 0;
            return psx_ir_parse(text.c_str(), &ir) && psx_ir_is_scale(ir) &&
                   PSX_IR_SCALE_BASE - ir > PSX_IR_RENDER_LIMIT;
        };
        if (exceeds_limit(opt->value)) opt->value = k_psx_ir_presets[PSX_IR_RENDER_LIMIT - 1].id;
        auto& choices = opt->choices;
        choices.erase(std::remove_if(choices.begin(), choices.end(),
            [](const auto& choice) {
                int ir = 0;
                return !psx_ir_parse(choice.value.c_str(), &ir) || !psx_ir_is_scale(ir) ||
                       PSX_IR_SCALE_BASE - ir > PSX_IR_RENDER_LIMIT;
            }), choices.end());
        for (auto& choice : choices) {
            int ir = 0;
            psx_ir_parse(choice.value.c_str(), &ir);
            const int scale = PSX_IR_SCALE_BASE - ir;
            choice.label = scale == 1 ? "Native (240p)" :
                std::to_string(scale) + "x (" + std::to_string(240 * scale) + "p)";
        }
    }
    return features;
}

static toml::array& rows(toml::value& doc, const char* key) {
    if (!doc.contains(key)) doc[key] = toml::array{};
    return doc.at(key).as_array();
}

bool save(const fs::path& path, std::vector<ModFeature>& features) {
    if (std::none_of(features.begin(), features.end(), [](const auto& f){ return f.dirty; }))
        return true;
    try {
        // Re-read on save so settings, resources and packages edited elsewhere survive.
        auto doc = state(path);
        doc["format_version"] = 2;
        auto& packages = rows(doc, "package");
        auto& entries = rows(doc, "feature");
        for (const auto& f : features) {
            if (!f.dirty) continue;
            if (std::none_of(packages.begin(), packages.end(), [&](const auto& row) {
                    return scalar(row.at("id")) == f.package_id;
                })) packages.emplace_back(toml::table{{"id", f.package_id}});
            auto it = std::find_if(entries.begin(), entries.end(), [&](const auto& row) {
                return matches(row, f);
            });
            if (it == entries.end()) {
                entries.emplace_back(toml::table{{"package_id", f.package_id}, {"id", f.feature_id}});
                it = entries.end() - 1;
            }
            (*it)["enabled"] = f.enabled;
            for (const auto& res : f.resources) {
                if (!res.dirty) continue;
                if (!res.path.empty()) (*it)["resources"][res.id] = res.path;
                else if (it->contains("resources")) it->at("resources").as_table().erase(res.id);
            }
            for (const auto& opt : f.options) {
                if (opt.dirty) (*it)["values"][opt.id] = opt.value;
            }
        }
        fs::create_directories(path.parent_path());
        if (!psx::atomic_write_file(path, toml::format(doc, 0))) return false;
        for (auto& f : features) {
            f.dirty = false;
            for (auto& res : f.resources) res.dirty = false;
            for (auto& opt : f.options) opt.dirty = false;
        }
        return true;
    } catch (const std::exception& err) {
        std::fprintf(stderr, "Cannot save mod settings: %s\n", err.what());
        return false;
    }
}
}
