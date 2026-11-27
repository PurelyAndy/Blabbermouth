#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RID_DIR="$ROOT_DIR/Blabbermouth/bin/Release/net11.0/linux-x64/publish"
APPDIR="$ROOT_DIR/build/linux/AppDir"
OUT="$ROOT_DIR/dist/Blabbermouth-linux-x64.AppImage"

rm -rf "$APPDIR"
mkdir -p "$APPDIR/usr/bin" "$APPDIR/usr/lib" "$APPDIR/usr/share/applications" "$APPDIR/usr/share/icons/hicolor/256x256/apps"
cp -a "$RID_DIR/." "$APPDIR/usr/bin/"
cp "$ROOT_DIR/Blabbermouth/Assets/blabbermouth-256.png" "$APPDIR/usr/share/icons/hicolor/256x256/apps/blabbermouth.png"
ln -sf usr/share/icons/hicolor/256x256/apps/blabbermouth.png "$APPDIR/blabbermouth.png"

cat > "$APPDIR/AppRun" <<'EOF'
#!/usr/bin/env bash
HERE="$(cd "$(dirname "$0")" && pwd)"
export LD_LIBRARY_PATH="$HERE/usr/bin:$HERE/usr/lib:${LD_LIBRARY_PATH:-}"
exec "$HERE/usr/bin/Blabbermouth" "$@"
EOF

cat > "$APPDIR/usr/share/applications/blabbermouth.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=Blabbermouth
Exec=Blabbermouth
Icon=blabbermouth
Categories=Utility;Audio;
Terminal=false
EOF
ln -sf usr/share/applications/blabbermouth.desktop "$APPDIR/blabbermouth.desktop"
chmod 0755 "$APPDIR/AppRun" "$APPDIR/usr/bin/Blabbermouth"

mkdir -p "$(dirname "$OUT")"
appimagetool "$APPDIR" "$OUT"
chmod 0755 "$OUT"
