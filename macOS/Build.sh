#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
out=${1:?An absolute output directory is required}
app="$out/Orbit Wheel.app"
mkdir -p "$app/Contents/"{Resources,MacOS,Helpers}
cp Info.plist "$app/Contents/"
cp OrbitWheel.icns Status.png "$app/Contents/Resources/"
plutil -lint Info.plist
xcrun clang test.c -o "$out/check"
"$out/check"
archs=()
for cpu in ${ARCHS:-$(uname -m)}; do
  dir="$out/$cpu"
  mkdir -p "$dir"
  flags=(-swift-version 5 -O -target "$cpu-apple-macosx13.0")
  xcrun swiftc "${flags[@]}" -module-name OrbitWheel -import-objc-header Gesture.h main.swift -o "$dir/OrbitWheel"
  xcrun swiftc "${flags[@]}" Uninstall.swift -o "$dir/Uninstall"
  xcrun swiftc "${flags[@]}" Stop.swift -o "$dir/Stop"
  archs+=("$dir")
done
combine(){
  local inputs=() dir
  for dir in "${archs[@]}"; do inputs+=("$dir/$1"); done
  if [[ ${#inputs[@]} == 1 ]]; then cp "${inputs[0]}" "$2"; else xcrun lipo -create "${inputs[@]}" -output "$2"; fi
}
combine OrbitWheel "$app/Contents/MacOS/Orbit Wheel"
combine Uninstall "$app/Contents/Helpers/OrbitUninstall"
combine Stop "$out/Stop"
codesign --force --sign - --identifier local.laomo.OrbitWheel.Uninstall "$app/Contents/Helpers/OrbitUninstall"
codesign --force --sign - "$app"
codesign --force --sign - "$out/Stop"
codesign --verify --strict --deep "$app"
"$app/Contents/MacOS/Orbit Wheel" --check-config
