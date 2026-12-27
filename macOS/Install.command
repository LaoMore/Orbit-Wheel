#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
base="$HOME/Applications"
support="$HOME/Library/Application Support/Orbit"
backup="$support/Previous.zip"
mkdir -p "$base" "$support"
lock="$base/.OrbitInstallLock"
mkdir "$lock" || { echo "另一个安装程序正在运行，或安装锁未释放。"; exit 1; }
tmp=""
old=""
new=""
committed=0
finish(){
  local status=$?
  trap - EXIT
  set +e
  if [[ "$committed" == 0 && -n "$tmp" ]]; then
    if [[ -n "$new" && -d "$new" ]]; then mv "$new" "$tmp/failed.app"; fi
    if [[ -d "$tmp/old.app" && ! -e "$old" ]]; then mv "$tmp/old.app" "$old" && open "$old"; fi
  fi
  if [[ -n "$tmp" && ( "$committed" == 1 || ! -e "$tmp/old.app" ) ]]; then rm -rf "$tmp"; fi
  rmdir "$lock"
  exit "$status"
}
trap finish EXIT
trap 'exit 1' INT TERM HUP
tmp=$(mktemp -d "$base/.OrbitBuild.XXXXXXXX")
verify(){
  local plist="$1/Contents/Info.plist" exe
  [[ -d "$1" && ! -L "$1" ]] || return 1
  [[ "$(plutil -extract CFBundleIdentifier raw -o - "$plist")" == local.laomo.OrbitWheel ]] || return 1
  exe=$(plutil -extract CFBundleExecutable raw -o - "$plist") || return 1
  [[ "$exe" == 'Orbit Wheel' || "$exe" == Orbit ]] || return 1
  [[ -x "$1/Contents/MacOS/$exe" ]] && codesign --verify --strict "$1"
}
for name in "Orbit Wheel.app" "Orbit.app"; do
  path="$base/$name"
  if [[ -e "$path" || -L "$path" ]]; then
    if [[ "$name" == Orbit.app && "$(plutil -extract CFBundleIdentifier raw -o - "$path/Contents/Info.plist" 2>/dev/null || true)" != local.laomo.OrbitWheel ]]; then continue; fi
    verify "$path" || { echo "已有应用校验失败。"; exit 1; }
    [[ -z "$old" ]] || { echo "有两份安装，请先保留其中一份。"; exit 1; }
    old="$path"
  fi
done
app="$tmp/Orbit Wheel.app"
if [[ "${1:-}" == --rollback ]]; then
  [[ -f "$backup" && ! -L "$backup" ]] || { echo "没有回退备份。"; exit 1; }
  ditto -x -k "$backup" "$tmp"
  if [[ -d "$tmp/Orbit.app" ]]; then app="$tmp/Orbit.app"; fi
elif [[ -f Payload.zip ]]; then
  ditto -x -k Payload.zip "$tmp"
else
  /bin/bash Build.sh "$tmp"
fi
verify "$app"
dest="$base/$(basename "$app")"
[[ "$dest" == "$old" || ( ! -e "$dest" && ! -L "$dest" ) ]] || exit 1
if [[ -n "$old" ]]; then
  [[ ! -L "$backup" && ! -d "$backup" ]] || exit 1
  ditto -c -k --keepParent "$old" "$tmp/Previous.zip"
fi
if [[ -x ./Stop ]]; then ./Stop --stop-previous
elif [[ -x "$tmp/Stop" ]]; then "$tmp/Stop" --stop-previous
else xcrun swift Stop.swift --stop-previous; fi
if [[ -n "$old" ]]; then mv "$old" "$tmp/old.app"; fi
mv "$app" "$dest"
new="$dest"
verify "$dest"
open "$dest"
if [[ -n "$old" ]]; then mv -f "$tmp/Previous.zip" "$backup"; fi
committed=1
echo "已安装到 $dest"
