#!/bin/bash
set -eu
export PATH=/usr/bin:/bin:/usr/sbin:/sbin
cd "$(dirname "$0")"
if [[ -f Sources.zip ]]; then
  unpack=$(mktemp -d)
  trap 'rm -rf "$unpack"' EXIT
  ditto -x -k Sources.zip "$unpack"
  cd "$unpack"
fi
if [[ -f Payload.zip ]]; then
  message="即将安装到个人应用程序文件夹，保留已有配置。旧版会退出。"
else
  message="安装到个人应用程序文件夹，保留已有配置。首次安装需 Xcode 或命令行工具，编译期间请稍候。也可选择导出预编译的通用 DMG，供其他 Mac 直接安装。"
fi
mode=local
if [[ -f Payload.zip ]]; then mode=prebuilt; fi
button=$(osascript - "$message" "$mode" <<'AS'
on run argv
  activate
  set optionsList to {"取消", "导出 DMG", "安装"}
  if item 2 of argv is "prebuilt" then set optionsList to {"取消","安装"}
  return button returned of (display dialog (item 1 of argv) with title "Orbit Wheel 1.0.0" buttons optionsList default button "安装" cancel button "取消")
end run
AS
) || exit 0

if [[ ! -f Payload.zip ]] && ! xcrun --find swiftc >/dev/null 2>&1; then
  osascript -e 'display dialog "需要 Apple 命令行工具。安装工具后请再次打开安装器。" buttons {"好"} with title "Orbit Wheel"'
  xcode-select --install
  exit 0
fi
log="$HOME/Library/Logs/Orbit Wheel Installer.log"
mkdir -p "$HOME/Library/Logs"
if [[ "$button" == '导出 DMG' ]]; then
  export OUTPUT_DIR
  OUTPUT_DIR=$(mktemp -d "$HOME/Downloads/OrbitWheel.XXXXXXXX")
  if /bin/bash Package.sh >"$log" 2>&1; then
    rm -f "$log"
    open -R "$OUTPUT_DIR/Orbit-Wheel-1.0.0.dmg"
  else
    open -t "$log"
    exit 1
  fi
elif /bin/bash Install.command >"$log" 2>&1; then
  rm -f "$log"
  osascript -e 'display notification "已安装，请从菜单栏打开设置并允许辅助功能。" with title "Orbit Wheel 1.0.0"' || true
else
  osascript -e 'display alert "安装未完成" message "请查看安装日志中的第一条错误信息。" as warning'
  open -t "$log"
  exit 1
fi
