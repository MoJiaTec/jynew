#!/usr/bin/env bash
# jynew 命令行打包（Unity 2022.3）
#
# 用法:
#   Tools/build/jynew_build.sh <platform> <outputDir> [--dev] [--ios-sdk simulator|device]
#       [--xcodebuild] [--extra-native-mods JYX2,OTHER]
#
#   platform   windows | android | mac | ios | linux
#   --dev      Development Build
#   --ios-sdk  iOS 导出 SDK，默认 device；simulator 可直接在模拟器运行（无需签名）
#   --xcodebuild  iOS 导出后继续用 xcodebuild 编译：simulator 产出 .app；device 做无签名编译校验，
#                 若设置了 JYNEW_APPLE_TEAM_ID 则改用自动签名并尝试真机可用包
#   --extra-native-mods  额外随包发布的 MOD Id，逗号分隔（如 JYX2）。只影响本次打包，
#                 不修改上游 ModSetting.asset 的 IsNativeMod 默认值
#
# 环境变量:
#   UNITY                Unity 可执行文件，默认 /Volumes/SSD/unity/2022.3.62f3c1/Unity.app/Contents/MacOS/Unity
#   JYNEW_PROJECT        可覆盖工程路径（例如从脚本副本运行时）
#   JYNEW_APPLE_TEAM_ID  iOS 真机签名用的 Team ID（工程内为占位值），设置后开启自动签名
#   JYNEW_IOS_BUNDLE_ID  覆盖 iOS Bundle Id（免费 Personal Team 需要用自己的唯一 Id）
#   JYNEW_EXTRA_NATIVE_MODS  同 --extra-native-mods
#
# 为什么分两步：Unity 2022 在脚本重载挂起时拒绝出包，而生成 xLua 绑定代码会产生新的 .cs，
# 所以先用一个进程生成，再用新进程（启动时把新代码编进编辑器）出包。
set -euo pipefail

PLATFORM="${1:?platform: windows|android|mac|ios|linux}"
OUT="${2:?outputDir}"
shift 2
DEV=0; IOS_SDK=device; XCB=0; EXTRA_MODS=""
while [ $# -gt 0 ]; do
  case "$1" in
    --dev) DEV=1 ;;
    --ios-sdk) IOS_SDK="$2"; shift ;;
    --xcodebuild) XCB=1 ;;
    --extra-native-mods) EXTRA_MODS="$2"; shift ;;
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

# 两个 Unity 进程都继承；命令行入口 BuildFromCommandLine 会读取它
if [ -n "$EXTRA_MODS" ]; then export JYNEW_EXTRA_NATIVE_MODS="$EXTRA_MODS"; fi

# Unity 编辑器启动时 Android 模块会拉起自带的 adb 做设备探测；在部分环境下该 adb 永远起不来，
# 而编辑器主线程会一直等它（日志停在 "Native extension for Android target not found"）。
# 只出包（不 Build And Run）时不需要 adb：后台 watchdog 只清理"Unity 自带 SDK 路径下、且未监听 5037"的 adb，Android 出包同样适用。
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
  # 只出包（不 Build And Run）时不需要 adb，Android 出包同样适用；卡住的 adb 会挂住编辑器主线程
  adb_watchdog & wd=$!
  local rc=0
  "$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget "$BT" -logFile "$log" "$@" || rc=$?
  if [ -n "$wd" ]; then kill "$wd" 2>/dev/null || true; wait "$wd" 2>/dev/null || true; fi
  if [ "$rc" != 0 ]; then
    echo "!! Unity 失败 (rc=$rc)，日志关键行："; grep -E "error CS|打包失败|\[JynewCLI\]|Error building" "$log" | tail -20 || true
    exit 1
  fi
}

TS="$(date +%Y%m%d_%H%M%S)"

# IFix 会在每次构建后往 Library/ScriptAssemblies/Assembly-CSharp.dll 注入
# IFix.ILFixDynamicMethodWrapper 等类型；xLua 生成器扫描程序集时会把它们写进
# DelegatesGensBridge.cs，而下次从源码重新编译后这些类型已不存在，报 CS0234。
# 因此每次构建前强制从源码重编译，并让生成器重新生成全部绑定（Gen 目录是可再生的、
# 被 git 忽略的生成物，旧版本移到同盘备份目录而不是删除）。
GEN="$PROJECT/Assets/XLua/Gen"
if [ -d "$GEN" ]; then
  TRASH="$(cd "$PROJECT/../.." && pwd)/jynew-trash"
  mkdir -p "$TRASH"
  mv "$GEN" "$TRASH/XLuaGen-${TS}" || { echo "!! 无法移走 $GEN"; exit 1; }
  echo "== 已备份旧 xLua 绑定到 $TRASH/XLuaGen-${TS}"
fi
rm -f "$PROJECT/Library/ScriptAssemblies/Assembly-CSharp.dll"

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
    SIGN_ARGS=(CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="")
  else
    DEST='generic/platform=iOS'
    if [ -n "${JYNEW_APPLE_TEAM_ID:-}" ]; then
      # 真机：交给 Xcode 自动签名（免费 Personal Team 需要 -allowProvisioningUpdates 联网申请描述文件）
      SIGN_ARGS=(-allowProvisioningUpdates "DEVELOPMENT_TEAM=$JYNEW_APPLE_TEAM_ID" CODE_SIGN_STYLE=Automatic)
    else
      # 未提供 Team：只做无签名编译/链接校验，不产出可安装的 ipa
      SIGN_ARGS=(CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="")
    fi
  fi
  echo "== xcodebuild ($IOS_SDK, $CONFIG)"
  xcodebuild -project "$OUT/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration "$CONFIG" \
    -destination "$DEST" -derivedDataPath "$DERIVED" "${SIGN_ARGS[@]}" \
    build 2>&1 | tee "$PROJECT/Logs/build_ios_${TS}_3xcode.log" | grep -E "error:|BUILD SUCCEEDED|BUILD FAILED" | tail -20
  test "${PIPESTATUS[0]}" = 0
  echo "== 产物："
  find "$DERIVED/Products" -maxdepth 2 -name '*.app' -print
fi
