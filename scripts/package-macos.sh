#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RID="${1:-osx-arm64}"
case "$RID" in osx-x64|osx-arm64) ;; *) echo "RID must be osx-x64 or osx-arm64" >&2; exit 2;; esac

PUBLISH_DIR="$ROOT_DIR/Blabbermouth/bin/Release/net11.0/$RID/publish"
APP_DIR="$ROOT_DIR/build/macos/$RID/Blabbermouth.app"
DIST_DIR="$ROOT_DIR/dist"

rm -rf "$APP_DIR"
mkdir -p "$APP_DIR/Contents/MacOS" "$APP_DIR/Contents/Resources"
cp -a "$PUBLISH_DIR/." "$APP_DIR/Contents/MacOS/"
cp "$ROOT_DIR/Blabbermouth/Assets/blabbermouth.icns" "$APP_DIR/Contents/Resources/blabbermouth.icns"
chmod 0755 "$APP_DIR/Contents/MacOS/Blabbermouth"

cat > "$APP_DIR/Contents/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleExecutable</key><string>Blabbermouth</string>
  <key>CFBundleIdentifier</key><string>io.github.PurelyAndy.Blabbermouth</string>
  <key>CFBundleName</key><string>Blabbermouth</string>
  <key>CFBundleIconFile</key><string>blabbermouth.icns</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>2.0.0</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSMicrophoneUsageDescription</key><string>Blabbermouth uses the microphone for speech recognition.</string>
</dict>
</plist>
EOF

mkdir -p "$DIST_DIR"
ZIP="$DIST_DIR/Blabbermouth-$RID.zip"
rm -f "$ZIP"
ditto -c -k --sequesterRsrc --keepParent "$APP_DIR" "$ZIP"

