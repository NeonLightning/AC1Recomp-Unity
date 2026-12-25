#!/usr/bin/env bash
# Build one private US AC1 disc from a finished package with no developer tools.
# Pass a new output directory outside the checkout. It contains private game data.
set -euo pipefail
image=$(realpath -e "${1:?AppImage or tar.gz required}")
disc=$(realpath -e "${2:?AC1 CUE with matching BIN, or CHD required}")
output=${3:?new private output directory required}
jobs=${BUILD_JOBS:-2}
case "$image" in
    *.AppImage) kind=appimage ;;
    *.tar.gz) kind=tar ;;
    *) echo "Expected AppImage or tar.gz" >&2; exit 2 ;;
esac
umask 077
mkdir "$output"
output=$(realpath "$output")
mounts=(-v "$disc:/disc/$(basename "$disc"):ro")
if [[ $disc == *.[cC][uU][eE] ]];then
    bin=$(sed -n 's/^[[:space:]]*FILE "\([^"]*\)" BINARY.*/\1/p' "$disc")
    [[ -n $bin && $bin != */* && $bin != *$'\n'* && -f $(dirname "$disc")/$bin ]]
    mounts+=(-v "$(dirname "$disc")/$bin:/disc/$bin:ro")
fi
docker run --rm -i --network none --user "$(id -u):$(id -g)" \
    -v "$image:/package:ro" "${mounts[@]}" -v "$output:/result" \
    -e HOME=/tmp/home -e RECOMPLAUNCHER=1 -e RECOMPLAUNCHER_DATA=/result \
    -e BUILD_JOBS="$jobs" -e CMAKE_BUILD_PARALLEL_LEVEL="$jobs" \
    -e CC=/nonexistent -e CXX=/nonexistent -e CFLAGS=-invalid \
    -w /tmp ac1-jammy-runtime bash -seu -- "$kind" "/disc/$(basename "$disc")" <<'CHECK'
set -o pipefail
mkdir "$HOME"
test -z "$(ls -A /result)"
for tool in cmake ninja python python3 cc c++ gcc g++ clang clang++ pkg-config glslc; do
    if command -v "$tool"; then echo "Unexpected host tool $tool" >&2; exit 1; fi
done
test "$(getconf GNU_LIBC_VERSION)" = "glibc 2.35"
echo "Empty data directory, Ubuntu 22.04 runtime only"
if [[ $1 == tar ]];then
    mkdir 'clean game'
    tar -xzf /package -C 'clean game' --strip-components=1
    entry='/tmp/clean game/ArmoredCoreLauncher'
else
    /package --appimage-extract >/dev/null
    entry=/tmp/squashfs-root/AppRun
fi
"$entry" --prepare "--ac1=$2"
cd /result
test -x AC1
test -s AC1.execution.json
grep -q 'PSX_HAVE_VULKAN=1' cache/build/build.ninja
grep -aq 'vulkan: device =' AC1
if [[ $1 == tar ]];then
    sdk=('/tmp/clean game/runtime/toolchain')
else
    sdk=(/result/cache/ACRecomp/toolchain-*)
fi
test "${#sdk[@]}" = 1
for pair in CMAKE_C_COMPILER:bin/clang CMAKE_CXX_COMPILER:bin/clang++ CMAKE_MAKE_PROGRAM:bin/ninja CMAKE_SYSROOT:sysroot;do
    grep "^${pair%:*}:" cache/build/CMakeCache.txt | grep -F "=${sdk[0]}/${pair#*:}"
done
grep '^OPENGL_gl_LIBRARY:' cache/build/CMakeCache.txt | grep -F "=${sdk[0]}/sysroot/"
ldd AC1 >cleanroom-libraries.txt
if grep 'not found' cleanroom-libraries.txt;then exit 1;fi
echo "Offline game build passed for $1"
CHECK
