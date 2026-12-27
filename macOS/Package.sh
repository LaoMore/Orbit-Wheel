#!/bin/bash
# macOS release build. The resulting installer includes the compiled universal app.
set -euo pipefail
cd "$(dirname "$0")"
dir=$(mktemp -d)
trap 'rm -rf "$dir"' EXIT
app="$dir/disk/Install Orbit Wheel.app"
res="$app/Contents/Resources"
out="${OUTPUT_DIR:-../dist}"
mkdir -p "$res" "$app/Contents/MacOS" "$out"
ARCHS='arm64 x86_64' /bin/bash Build.sh "$dir/out"
cp Installer/Info.plist "$app/Contents/"
cp Installer/Launch.sh Install.command OrbitWheel.icns "$dir/out/Stop" "$res/"
ditto -c -k --keepParent "$dir/out/Orbit Wheel.app" "$res/Payload.zip"
xcrun clang -Os -arch arm64 -arch x86_64 -mmacosx-version-min=13.0 Installer/Launcher.c -o "$app/Contents/MacOS/Install"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
hdiutil create -volname 'Orbit Wheel 1.0.0' -srcfolder "$dir/disk" -format UDZO -ov "$out/Orbit-Wheel-1.0.0.dmg"
hdiutil verify "$out/Orbit-Wheel-1.0.0.dmg"
