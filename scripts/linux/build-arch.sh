#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
VERSION="${VERSION:-1.1.0.2}"
PUBLISH="$ROOT/.build/arch-publish"
PACKAGE_ROOT="$ROOT/.build/arch-root"
PACKAGE="$ROOT/dist/triangulum-speech-${VERSION}-1-x86_64.pkg.tar.zst"
mkdir -p "$ROOT/dist" "$PUBLISH" "$PACKAGE_ROOT"
rm -rf "$PUBLISH"/* "$PACKAGE_ROOT"/* "$PACKAGE"
dotnet publish "$ROOT/src/TriangulumSpeech.Linux/TriangulumSpeech.Linux.csproj" \
  -c Release -r linux-x64 --self-contained true -o "$PUBLISH" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
cp "$ROOT/scripts/linux/setup-backend.sh" "$PUBLISH/setup-backend.sh"
mkdir -p "$PACKAGE_ROOT/opt/triangulum-speech" "$PACKAGE_ROOT/usr/bin" "$PACKAGE_ROOT/usr/share/applications"
cp -a "$PUBLISH/." "$PACKAGE_ROOT/opt/triangulum-speech/"
cat > "$PACKAGE_ROOT/usr/bin/triangulum-speech" <<'LAUNCHER'
#!/usr/bin/env bash
exec /opt/triangulum-speech/triangulum-speech "$@"
LAUNCHER
chmod 0755 "$PACKAGE_ROOT/usr/bin/triangulum-speech"
cat > "$PACKAGE_ROOT/usr/share/applications/triangulum-speech.desktop" <<'DESKTOP'
[Desktop Entry]
Name=Triangulum Speech
Comment=Convert documents to speech with Edge TTS
Exec=triangulum-speech
Terminal=false
Type=Application
Categories=AudioVideo;Utility;
DESKTOP
cat > "$PACKAGE_ROOT/.PKGINFO" <<PKGINFO
pkgname = triangulum-speech
pkgbase = triangulum-speech
pkgver = ${VERSION}-1
pkgdesc = Document-to-speech application using Edge TTS
url = https://github.com/anafibnshahibul/Triangulam-Speech
builddate = $(date +%s)
packager = Triangulum Speech
size = $(du -sk "$PACKAGE_ROOT" | awk '{print $1 * 1024}')
arch = x86_64
license = MIT
depend = python
depend = python-pip
depend = tesseract
depend = ffmpeg
PKGINFO
tar --sort=name --mtime='UTC 1970-01-01' --owner=0 --group=0 --numeric-owner -C "$PACKAGE_ROOT" -I zstd -cf "$PACKAGE" .
echo "Created $PACKAGE"
