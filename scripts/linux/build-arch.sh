#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
PUBLISH="$ROOT/.build/arch-publish"
PACKAGE_BUILD="$ROOT/.build/arch-package"
mkdir -p "$ROOT/dist" "$PUBLISH" "$PACKAGE_BUILD"
rm -rf "$PUBLISH"/* "$PACKAGE_BUILD"/*
dotnet publish "$ROOT/src/TriangulumSpeech.Linux/TriangulumSpeech.Linux.csproj" \
  -c Release -r linux-x64 --self-contained true -o "$PUBLISH" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
cp "$ROOT/scripts/linux/setup-backend.sh" "$PUBLISH/setup-backend.sh"
cp "$ROOT/Packaging/arch/PKGBUILD" "$PACKAGE_BUILD/PKGBUILD"
cp -a "$PUBLISH" "$PACKAGE_BUILD/arch-publish"
(
    cd "$PACKAGE_BUILD"
    makepkg --nodeps --cleanbuild --force --outdir "$ROOT/dist"
)
