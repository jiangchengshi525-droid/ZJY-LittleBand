#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p macos/build
work=$(mktemp -d "$PWD/macos/build/run.XXXXXX")
trap 'rm -rf "$work"' EXIT
icon="$work/AppIcon.iconset"
mkdir -p "$icon"
for size in 16 32 128 256 512; do
  for scale in 1 2; do
    suffix=""
    if [[ $scale == 2 ]]; then suffix="@2x"; fi
    px=$((size*scale))
    sips -z "$px" "$px" "音乐桌宠六人组/01-红衬衫吉他手.png" \
      --out "$icon/icon_${size}x${size}${suffix}.png" >/dev/null
  done
done
app="$work/image/LittleBand.app"
res="$app/Contents/Resources"
mkdir -p "$app/Contents/MacOS" "$res/Assets"
iconutil -c icns "$icon" -o "$res/AppIcon.icns"
for arch in arm64 x86_64; do
  xcrun swiftc -swift-version 5 -O -parse-as-library -target "$arch-apple-macosx13.0" \
    -framework CoreAudio -framework IOKit -framework Network -sdk "$(xcrun --sdk macosx --show-sdk-path)" macos/Sources/*.swift -o "$work/$arch"
done
exe="$app/Contents/MacOS/LittleBand"
lipo -create "$work/arm64" "$work/x86_64" -output "$exe"
lipo "$exe" -verify_arch arm64 x86_64
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>com.littleband.desktop</string>
<key>CFBundleExecutable</key><string>LittleBand</string>
<key>CFBundleName</key><string>LittleBand</string>
<key>CFBundleDisplayName</key><string>小小乐队</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleVersion</key><string>639</string>
<key>CFBundleShortVersionString</key><string>6.38.1</string>
<key>LSMinimumSystemVersion</key><string>13.0</string>
<key>LSUIElement</key><true/>
<key>NSHighResolutionCapable</key><true/>
<key>CFBundleIconFile</key><string>AppIcon</string>
</dict></plist>
PLIST
plutil -lint "$app/Contents/Info.plist"
for dir in 音乐桌宠六人组 盘腿形态 坐栏形态 坐栏形态反 盘腿动物 坐栏动物 坐栏动物反 盘腿寿星 坐栏寿星 坐栏寿星反 盘腿派对 坐栏派对 坐栏派对反 盘腿圣诞 盘腿围巾 坐栏围巾 坐栏围巾反 坐栏 坐栏反 坐栏圣诞 坐栏圣诞反 打盹 顶趴 左趴 右趴 拎起 站姿 侧走 侧走B 接班 回头 过渡视频帧 走路视频帧 配饰; do
  while IFS= read -r -d '' file; do
    mkdir -p "$res/Assets/${file%/*}"
    cp -X "$file" "$res/Assets/$file"
  done < <(find "$dir" -type f -name '*.png' -print0)
done
count=$(find "$res/Assets" -name '*.png' | wc -l)
[ "$count" -eq 411 ]
codesign --force --deep --sign - "$app"
codesign --verify --deep --strict "$app"
"$exe" --test
ln -s /Applications "$work/image/Applications"
hdiutil create -ov -format UDZO -volname "LittleBand 6.38 Beta" -srcfolder "$work/image" LittleBand-macOS-v6.38-beta.dmg
if [[ -e macos/build/LittleBand.app ]]; then mv macos/build/LittleBand.app "$work/previous.app"; fi
mv "$app" macos/build/LittleBand.app
