#!/usr/bin/env bash
# Rebuild xLua native libraries for Apple platforms (Lua 5.3.5, xLua lib version 105).
#
# Outputs (written straight into the Unity project):
#   Assets/Plugins/xlua.bundle/Contents/MacOS/xlua  macOS universal  (x86_64 + arm64)
#   Assets/Plugins/iOS/libxlua.a                    iOS device arm64 + simulator x86_64, no bitcode
#
# The original prebuilt binaries shipped with jynew were x86_64/i386 (macOS, no Apple Silicon)
# and armv7/arm64 with embedded bitcode (iOS, no simulator slice). Neither works for a
# Unity 2022.3 universal macOS player or an iOS simulator build with Xcode 16+.
#
# Usage:
#   XLUA_SRC=/path/to/Tencent/xLua ./build_apple.sh
# Requires: Xcode command line tools, cmake >= 3.20, ninja (both available via `pip install cmake ninja`).
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
PROJECT="$(cd "$HERE/../.." && pwd)"                 # jyx2/
XLUA_SRC="${XLUA_SRC:?set XLUA_SRC to a Tencent/xLua checkout}"
WORK="${WORK:-$PROJECT/Temp/xlua-native}"
MACOS_MIN="${MACOS_MIN:-10.13}"
IOS_MIN="${IOS_MIN:-12.0}"
GEN=(-G Ninja -DCMAKE_BUILD_TYPE=Release)

rm -rf "$WORK" && mkdir -p "$WORK"
cp -R "$XLUA_SRC/build" "$WORK/src"
# The prebuilt libs shipped with jynew also exported luaopen_perflib (xLua profiler); keep parity.
cp "$XLUA_SRC/WebGLPlugins/perflib.c" "$WORK/src/perflib.c"
GEN+=(-DTHIRDPART_SRC="$WORK/src/perflib.c")
CML="$WORK/src/CMakeLists.txt"

# Patch 1: bitcode is deprecated since Xcode 14 and rejected by Xcode 16+ toolchains.
# Patch 2: architectures come from the command line instead of Xcode-only $(ARCHS_*) variables.
# Patch 3: set_xcode_property only exists in the legacy ios.toolchain.cmake.
# (perl instead of sed -i: works with both BSD and GNU userlands)
perl -i -ne 'print unless /-fembed-bitcode|set\(CMAKE_OSX_ARCHITECTURES|set_xcode_property/' "$CML"
if grep -qE 'fembed-bitcode|ARCHS_STANDARD|set_xcode_property' "$CML"; then echo "patch failed"; exit 1; fi

build() { # <name> <cmake args...>
  local name="$1"; shift
  cmake -S "$WORK/src" -B "$WORK/$name" "${GEN[@]}" "$@" >/dev/null
  cmake --build "$WORK/$name" --target xlua
}

echo "== macOS universal (x86_64;arm64, min $MACOS_MIN)"
build osx -DCMAKE_OSX_ARCHITECTURES="x86_64;arm64" -DCMAKE_OSX_DEPLOYMENT_TARGET="$MACOS_MIN"

echo "== iOS device (arm64, min $IOS_MIN)"
build ios_device -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_SYSROOT=iphoneos \
  -DCMAKE_OSX_ARCHITECTURES=arm64 -DCMAKE_OSX_DEPLOYMENT_TARGET="$IOS_MIN"

echo "== iOS simulator (x86_64, min $IOS_MIN)"
build ios_sim -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_SYSROOT=iphonesimulator \
  -DCMAKE_OSX_ARCHITECTURES=x86_64 -DCMAKE_OSX_DEPLOYMENT_TARGET="$IOS_MIN"

MAC_BIN="$(find "$WORK/osx" -path '*xlua.bundle/Contents/MacOS/xlua' -type f | head -1)"
[ -n "$MAC_BIN" ] || { echo "macOS bundle not found"; exit 1; }

# Keep the existing bundle folder, Info.plist and .meta GUIDs; only swap the Mach-O.
cp "$MAC_BIN" "$PROJECT/Assets/Plugins/xlua.bundle/Contents/MacOS/xlua"
lipo -create "$WORK/ios_device/libxlua.a" "$WORK/ios_sim/libxlua.a" \
  -output "$PROJECT/Assets/Plugins/iOS/libxlua.a"

echo "== result"
lipo -info "$PROJECT/Assets/Plugins/xlua.bundle/Contents/MacOS/xlua"
lipo -info "$PROJECT/Assets/Plugins/iOS/libxlua.a"
