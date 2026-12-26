#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
RID="${RID:-linux-x64}"
ARCH="${ARCH:-x86_64}"
VERSION="${VERSION:-1.1.0.2}"
APPIMAGETOOL="${APPIMAGETOOL:-appimagetool}"
PUBLISH="$ROOT/.build/appimage-publish-$ARCH"
APPDIR="$ROOT/.build/TriangulumSpeech.AppDir-$ARCH"
OUTPUT="$ROOT/dist/TriangulumSpeech-${VERSION}-${ARCH}.AppImage"

rm -rf "$PUBLISH" "$APPDIR" "$OUTPUT"
mkdir -p "$ROOT/dist" "$APPDIR/usr/lib/triangulum-speech" "$APPDIR/usr/bin" "$APPDIR/usr/share/applications"
dotnet publish "$ROOT/src/TriangulumSpeech.Linux/TriangulumSpeech.Linux.csproj" \
  -c Release -r "$RID" --self-contained true -o "$PUBLISH" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
cp -a "$PUBLISH/." "$APPDIR/usr/lib/triangulum-speech/"
cat > "$APPDIR/AppRun" <<'LAUNCHER'
#!/usr/bin/env bash
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/lib/triangulum-speech/triangulum-speech" "$@"
LAUNCHER
cat > "$APPDIR/usr/share/applications/triangulum-speech.desktop" <<'DESKTOP'
[Desktop Entry]
Name=Triangulum Speech
Comment=Convert documents to speech with Edge TTS
Exec=triangulum-speech
Terminal=false
Type=Application
Categories=AudioVideo;Utility;
DESKTOP
cp "$APPDIR/usr/share/applications/triangulum-speech.desktop" "$APPDIR/triangulum-speech.desktop"
chmod 0755 "$APPDIR/AppRun"
APPIMAGE_EXTRACT_AND_RUN=1 "$APPIMAGETOOL" "$APPDIR" "$OUTPUT"
echo "Created $OUTPUT"
