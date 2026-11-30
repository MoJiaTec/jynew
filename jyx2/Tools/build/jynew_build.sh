#!/usr/bin/env bash
# jynew 命令行打包（Unity 2022.3）
#
# 用法:
#   Tools/build/jynew_build.sh <platform> <outputDir> [--dev] [--ios-sdk simulator|device] [--xcodebuild]
#
#   platform   windows | android | mac | ios | linux
#   --dev      Development Build
#   --ios-sdk  iOS 导出 SDK，默认 device；simulator 可直接在模拟器运行（无需签名）
#   --xcodebuild  iOS 导出后继续用 xcodebuild 编译（simulator 产出 .app；device 做无签名编译校验）
#
# 环境变量:
#   UNITY                Unity 可执行文件，默认 /Volumes/SSD/unity/2022.3.62f3c1/Unity.app/Contents/MacOS/Unity
#   JYNEW_APPLE_TEAM_ID  iOS 真机签名用的 Team ID（工程内为占位值），设置后开启自动签名
#   JYNEW_IOS_BUNDLE_ID  覆盖 iOS Bundle Id（免费 Personal Team 需要用自己的唯一 Id）
#
# 为什么分两步：Unity 2022 在脚本重载挂起时拒绝出包，而生成 xLua 绑定代码会产生新的 .cs，
# 所以先用一个进程生成，再用新进程（启动时把新代码编进编辑器）出包。
set -euo pipefail

PLATFORM="${1:?platform: windows|android|mac|ios|linux}"
OUT="${2:?outputDir}"
shift 2
DEV=0; IOS_SDK=device; XCB=0
while [ $# -gt 0 ]; do
  case "$1" in
    --dev) DEV=1 ;;
    --ios-sdk) IOS_SDK="$2"; shift ;;
    --xcodebuild) XCB=1 ;;
    *) echo "unknown arg: $1"; exit 2 ;;
  esac
  shift
done

HERE="$(cd "$(dirname "$0")" && pwd)"
# JYNEW_PROJECT 可覆盖工程路径（例如从脚本副本运行时）
PROJECT="${JYNEW_PROJECT:-$(cd "$HERE/../.." && pwd)}"
[ -f "$PROJECT/ProjectSettings/ProjectVersion.txt" ] || { echo "不是 Unity 工程目录: $PROJECT（可设置 JYNEW_PROJECT）"; exit 2; }
UNITY="${UNITY:-/Volumes/SSD/unity/2022.3.62f3c1/Unity.app/Contents/MacOS/Unity}"
mkdir -p "$OUT" "$PROJECT/Logs"
OUT="$(cd "$OUT" && pwd)"

case "$PLATFORM" in
  windows) BT=Win64 ;;
  android) BT=Android ;;
  mac)     BT=OSXUniversal ;;
  ios)     BT=iOS ;;
  linux)   BT=Linux64 ;;
  *) echo "unsupported platform: $PLATFORM"; exit 2 ;;
esac

# Unity 编辑器启动时 Android 模块会拉起自带的 adb 做设备探测；在部分环境下该 adb 永远起不来，
# 而编辑器主线程会一直等它（日志停在 "Native extension for Android target not found"）。
# 非 Android 构建不需要 adb：后台 watchdog 只清理"Unity 自带 SDK 路径下、且未监听 5037"的 adb。
UNITY_ADB_DIR="$(dirname "$(dirname "$(dirname "$UNITY")")")"   # .../Unity.app
UNITY_ADB_DIR="$(dirname "$UNITY_ADB_DIR")/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb"
adb_watchdog() {
  local pid exe listening
  while sleep 20; do
    for pid in $(pgrep -x adb || true); do
      exe="$(lsof -p "$pid" 2>&1 | awk '$4=="txt"{print $9; exit}')"
      [ "$exe" = "$UNITY_ADB_DIR" ] || continue
      listening="$(lsof -nP -iTCP:5037 -sTCP:LISTEN 2>&1 | grep -c LISTEN || true)"
      [ "${listening:-0}" -gt 0 ] && continue
      echo "   (watchdog) 清理挂起的 Unity adb pid=$pid"
      kill "$pid" || true
    done
  done
}

run_unity() { # <log> <args...>
  local log="$1"; shift
  echo "== Unity $* (log: $log)"
  local wd=""
  if [ "$PLATFORM" != android ]; then adb_watchdog & wd=$!; fi
  local rc=0
  "$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget "$BT" -logFile "$log" "$@" || rc=$?
  if [ -n "$wd" ]; then kill "$wd" || true; fi
  if [ "$rc" != 0 ]; then
    echo "!! Unity 失败 (rc=$rc)，日志关键行："; grep -E "error CS|打包失败|\[JynewCLI\]|Error building" "$log" | tail -20 || true
    exit 1
  fi
}

TS="$(date +%Y%m%d_%H%M%S)"
run_unity "$PROJECT/Logs/build_${PLATFORM}_${TS}_1gen.log" \
  -executeMethod Editor.JynewBuildTools.GenerateXLuaFromCommandLine

ARGS=(-executeMethod Editor.JynewBuildTools.BuildFromCommandLine -jynewPlatform "$PLATFORM" -jynewOutput "$OUT")
[ "$DEV" = 1 ] && ARGS+=(-jynewDev)
[ "$PLATFORM" = ios ] && ARGS+=(-jynewIosSdk "$IOS_SDK")
run_unity "$PROJECT/Logs/build_${PLATFORM}_${TS}_2build.log" "${ARGS[@]}"

echo "== Unity 输出: $OUT"

if [ "$PLATFORM" = ios ] && [ "$XCB" = 1 ]; then
  CONFIG=Release; [ "$DEV" = 1 ] && CONFIG=Debug
  DERIVED="$OUT/build"
  if [ "$IOS_SDK" = simulator ]; then
    DEST='generic/platform=iOS Simulator'
  else
    DEST='generic/platform=iOS'
  fi
  echo "== xcodebuild ($IOS_SDK, $CONFIG)"
  xcodebuild -project "$OUT/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration "$CONFIG" \
    -destination "$DEST" -derivedDataPath "$DERIVED" \
    CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" \
    build 2>&1 | tee "$PROJECT/Logs/build_ios_${TS}_3xcode.log" | grep -E "error:|BUILD SUCCEEDED|BUILD FAILED" | tail -20
  test "${PIPESTATUS[0]}" = 0
  find "$DERIVED/Build/Products" -maxdepth 2 -name '*.app' -print
fi
