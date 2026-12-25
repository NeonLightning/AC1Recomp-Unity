// Match the guest FPS window even when the cadence log uses shorter intervals.
#ifdef PSX_HAVE_VULKAN
extern "C" unsigned ac1_take_fence_peak_us(void);
#endif
static struct {
    uint64_t work, peak, frames, compiling, compile_peak;
    unsigned fence_us, over_budget, over_double;
} unity_perf;

static void unity_cache_status_sample() {
    static int previous = 0;
    const int busy = autocompile_busy();
    if (busy == previous) return;
    // Retry a failed publication on the next sample, even if compilation ended.
    previous = -1;
    const char* dir = std::getenv("AC1_UI_DIR");
    if (!dir) return;
    const char* state = "building";
    if (!busy) {
        char status[8192];
        const int length = autocompile_status_json(status, sizeof(status));
        state = "unknown";
        if (length > 0 && std::strstr(status, "\"shard_result_seen\":1")) {
            state = "ready";
            if (!std::strstr(status, "\"last_exit\":0") ||
                !std::strstr(status, "\"shard_fail\":0"))
                state = "failed";
        }
    }
    const auto path = std::string(dir) + "/cache";
    const auto tmp = path + ".new";
    if (auto* file = std::fopen(tmp.c_str(), "w")) {
        std::fputs(state, file);
        std::fputc('\n', file);
        if (std::fclose(file)) return;
#ifdef _WIN32
        // The Windows CRT refuses to rename over the existing building status.
        if (MoveFileExA(tmp.c_str(), path.c_str(), MOVEFILE_REPLACE_EXISTING))
            previous = busy;
#else
        if (std::rename(tmp.c_str(), path.c_str()) == 0) previous = busy;
#endif
    }
}

static void unity_perf_sample() {
    static uint64_t previous;
    const uint64_t ticks = g_runtime_perf.guest_work_ticks;
    if (s_fps_last_time && ticks >= previous) {
        unity_perf.work += ticks - previous;
        unity_perf.peak = std::max(unity_perf.peak, ticks - previous);
        ++unity_perf.frames;
        if (autocompile_busy()) {
            ++unity_perf.compiling;
            const double budget = SDL_GetPerformanceFrequency() / guest_video_standard_hz();
            const uint64_t elapsed = ticks - previous;
            unity_perf.over_budget += elapsed > budget;
            unity_perf.over_double += elapsed > 2 * budget;
            unity_perf.compile_peak = std::max(unity_perf.compile_peak, ticks - previous);
        }
    } else unity_perf = {};
    previous = ticks;
#ifdef PSX_HAVE_VULKAN
    if (g_vk_active) {
        const unsigned peak = ac1_take_fence_peak_us();
        if (s_fps_last_time) unity_perf.fence_us = std::max(unity_perf.fence_us, peak);
    }
#endif
}

static void unity_perf_report(char *osd, size_t capacity) {
    double fill, target, correction;
    uint64_t underruns, drops;
    int legacy, rate;
    const int audio = psx_audio_out_stats(&fill, &target, &underruns, &drops,
                                          &correction, &legacy, &rate);
    char sound[112] = "Audio off";
    if (audio) std::snprintf(sound, sizeof sound,
        "Audio %.0f ms  |  Underruns %llu  |  Dropped audio frames %llu",
        fill, (unsigned long long)underruns, (unsigned long long)drops);
    char fence[48] = "";
    if (g_vk_active) std::snprintf(fence, sizeof fence, "  |  VK fence max %.2f ms",
                                  unity_perf.fence_us / 1000.0);
    const size_t used = std::strlen(osd);
    std::snprintf(osd + used, capacity - used,
        "\nSimulation %.2f ms avg  %.2f ms max%s\n%s\nCompiler busy %llu frames  |  Simulation max %.2f ms",
        runtime_perf_ticks_ms(unity_perf.work) / std::max<uint64_t>(1, unity_perf.frames),
        runtime_perf_ticks_ms(unity_perf.peak), fence, sound,
        (unsigned long long)unity_perf.compiling, runtime_perf_ticks_ms(unity_perf.compile_peak));
    std::fprintf(stdout, "AC1 performance: %s  idle_cycles=%llu\n", osd,
                 (unsigned long long)g_idle_skip_cycles);
    if (unity_perf.compiling)
        std::fprintf(stdout, "Cache simulation: %llu frames over_budget=%u over_double=%u\n",
                     (unsigned long long)unity_perf.compiling,
                     unity_perf.over_budget, unity_perf.over_double);
    unity_perf = {};
}
