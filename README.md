# Triangulum Speech

**Version 1.1.0.1 · Document-to-speech for Windows**

Triangulum Speech converts documents, images, and typed text into audio. Use installed Windows voices offline, or install optional Edge neural voices for natural-sounding online speech. The application uses C# and WPF, Python for text extraction and online speech, and a small C++ Explorer integration.

## Features

- Read PDF, DOCX, TXT, Markdown, CSV, LOG, and common image formats; edit extracted text before creating audio.
- Extract text and perform OCR locally with PyMuPDF, python-docx, Pillow, and Tesseract.
- Use installed Windows SAPI voices offline, or Edge neural voices online. Edge TTS requires no API key.
- Preview speech, adjust speed and volume, and save WAV or MP3.
- Open supported files from the Windows File Explorer context menu.

Edge Neural stays visible in the engine selector. If its dependency is missing, choose **Install Edge TTS**; the app installs it into a separate per-user environment under `%LOCALAPPDATA%\TriangulumSpeech`, leaving the offline extraction environment unchanged. Installation and voice discovery require internet access. Before the first online synthesis, the app asks permission to send the edited text and voice settings. Edge TTS uses a community client for an online Microsoft Edge endpoint; it is not an official Microsoft developer API, and service availability may change.

## Requirements

- Windows 10 version 2004 or later, or Windows 11 (x64)
- .NET 8 SDK and 64-bit Python 3.11+ for development and Python backend tasks
- Tesseract OCR for image-based text extraction
- Internet access only for optional online speech and dependency downloads

## Build and test

Run from PowerShell at the repository root:

```powershell
# Provision Python packages and local OCR assets
.\scripts\Setup-OfflineBackend.ps1 `
  -PythonExe 'C:\Python314\python.exe' `
  -TesseractSourcePath 'C:\Program Files\Tesseract-OCR'

# Run the C# and Python tests
dotnet test .\TriangulumSpeech.sln -c Release
python -m unittest discover -s .\backend -p 'test_*.py' -v

# Publish the app and native Explorer extension
.\scripts\Build.ps1 -Configuration Release
```

The offline setup installs only extraction dependencies. Edge TTS is installed on demand from the app; its pinned dependency is in `backend\requirements-edge.txt`. SAPI synthesis tests need Windows and an installed voice. OCR tests may need local Tesseract data.

## Build and install the MSIX

Install the Windows SDK build tools, then run:

```powershell
.\scripts\Build-MSIX.ps1 -CreateDevelopmentCertificate
.\scripts\Trust-DevCertificate.ps1  # Administrator PowerShell; development machines only
.\scripts\Install-MSIX.ps1
```

The build publishes to `.build\publish`, stages under `.build\msix-stage`, and creates `TriangulumSpeech-1.1.0.1.msix` plus its public development certificate. The development certificate is self-signed and intended only for testing. Use a trusted publisher certificate for distribution; never distribute a private signing key.

## Project layout

- `src/TriangulumSpeech.App/` — WPF UI, speech services, and assets
- `src/TriangulumShellExt/` — native C++ Explorer command
- `backend/` — Python extraction, Edge TTS adapter, setup script, and tests
- `tests/TriangulumSpeech.Tests/` — .NET unit tests
- `Packaging/` and `scripts/` — MSIX manifest and build/setup/install helpers

## Privacy and limitations

File reading, extraction, OCR, and SAPI synthesis run locally. Edge voice discovery contacts the online service; synthesis sends text and voice settings only after consent. Consent can be revoked in the app. Password-protected PDFs and legacy `.doc` files are unsupported. Extracted text is limited to 1,000,000 characters.
