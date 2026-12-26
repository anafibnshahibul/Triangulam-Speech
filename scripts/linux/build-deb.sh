#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CONFIGURATION="${CONFIGURATION:-Release}"
RID="${RID:-linux-x64}"
VERSION="${VERSION:-1.1.0.2}"
DPKG_ARCH="${DPKG_ARCH:-${RID/linux-x64/amd64}}"
DPKG_ARCH="${DPKG_ARCH/linux-arm64/arm64}"
STAGE="$ROOT/.build/linux-deb-stage"
PUBLISH="$ROOT/.build/linux-publish"
PACKAGE="$ROOT/dist/triangulum-speech_${VERSION}_${DPKG_ARCH}.deb"

rm -rf "$STAGE" "$PUBLISH" "$PACKAGE"
mkdir -p "$ROOT/dist"
dotnet publish "$ROOT/src/TriangulumSpeech.Linux/TriangulumSpeech.Linux.csproj" \
  -c "$CONFIGURATION" -r "$RID" --self-contained true -o "$PUBLISH" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

mkdir -p "$STAGE/DEBIAN" "$STAGE/opt/triangulum-speech" "$STAGE/usr/bin" "$STAGE/usr/share/applications"
cp -a "$PUBLISH/." "$STAGE/opt/triangulum-speech/"
cp "$ROOT/scripts/linux/setup-backend.sh" "$STAGE/opt/triangulum-speech/"
cat > "$STAGE/usr/bin/triangulum-speech" <<'LAUNCHER'
#!/usr/bin/env bash
exec /opt/triangulum-speech/triangulum-speech "$@"
LAUNCHER
cat > "$STAGE/usr/share/applications/triangulum-speech.desktop" <<'DESKTOP'
[Desktop Entry]
Name=Triangulum Speech
Comment=Convert documents to speech with Edge TTS
Exec=triangulum-speech
Terminal=false
Type=Application
Categories=AudioVideo;Utility;
DESKTOP
cat > "$STAGE/DEBIAN/control" <<CONTROL
Package: triangulum-speech
Version: $VERSION
Section: sound
Priority: optional
Architecture: $DPKG_ARCH
Maintainer: Triangulum Speech
Depends: python3, python3-venv, tesseract-ocr, ffmpeg
Description: Document-to-speech application using Edge TTS
 Reads local documents and images, then creates MP3 or WAV speech audio.
CONTROL
chmod 0755 "$STAGE/usr/bin/triangulum-speech" "$STAGE/opt/triangulum-speech/setup-backend.sh"
dpkg-deb --build "$STAGE" "$PACKAGE"
echo "Created $PACKAGE"
