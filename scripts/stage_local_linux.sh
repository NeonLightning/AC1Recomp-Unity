#!/usr/bin/env bash
# Install a prepared private Linux profile without touching release archives.
set -euo pipefail
cd "$(dirname "$0")/.."
kit=$(realpath "${1:?Pass the extracted Linux kit directory}")
profile=$(realpath "${2:?Pass a prepared three-game data directory}")
out=$PWD/build/linux
[[ "$profile" != "$out" && -x "$kit/ArmoredCoreLauncher" ]]
for exe in AC1 ArmoredCoreProjectPhantasma ArmoredCoreMasterOfArena; do
    test -x "$profile/$exe" || { echo "Missing $exe" >&2; exit 1; }
done
test -f "$profile/unity-player/libAC1Frontend.so"
mkdir -p "$out"/{cache,logs,saves,mods}
# Do not import the machine-specific CMake cache, saves, logs or preferences.
rsync -a --exclude=/overlay_toolchain/clang-sdk --exclude=/overlay_toolchain/compiler.txt --exclude=/cache --exclude=/logs --exclude=/saves --exclude=/mods \
    --exclude=settings.toml --exclude=keybinds.ini --exclude=input.ini \
    --exclude='overlay_captures*' --exclude='*.pst' --exclude='*.mcd' \
    --exclude='/*_Data' \
    "$profile/" "$out/"
rsync -a "$kit/runtime/scripts/" "$out/scripts/"
rsync -a --ignore-existing "$profile/mods/" "$out/mods/"
for path in mods/*/replacement mods/undub; do
    [[ -d "$path" ]] || continue
    mkdir -p "$out/$path"
    rsync -a --ignore-existing --exclude=TRACKS.windows.txt "$path/" "$out/$path/"
done
install -m 755 "$kit/ArmoredCoreLauncher" "$out/ArmoredCoreLauncher"
python3 -B scripts/linux_overlay_sdk.py "$out/overlay_toolchain"
