#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
PUBLISH="$ROOT/Packaging/arch/.build/arch-publish"
mkdir -p "$ROOT/dist" "$PUBLISH"
rm -rf "$PUBLISH"/*
dotnet publish "$ROOT/src/TriangulumSpeech.Linux/TriangulumSpeech.Linux.csproj" \
  -c Release -r linux-x64 --self-contained true -o "$PUBLISH" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
cp "$ROOT/scripts/linux/setup-backend.sh" "$PUBLISH/setup-backend.sh"
(
    cd "$ROOT/Packaging/arch"
    makepkg --nodeps --cleanbuild --force --outdir "$ROOT/dist"
)
