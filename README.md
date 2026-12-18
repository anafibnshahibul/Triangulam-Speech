# Triangulum Speech

**Version 1.1.0.0 · Document-to-speech for Windows**

Triangulum Speech turns documents, images, and typed text into audio. Use installed Windows voices completely offline, or choose an online neural voice when connected. The Windows desktop app is built with C# and WPF; Python handles text extraction and the optional online voice adapter, and a small C++ component adds Explorer integration.

## Features

- Open PDF, DOCX, TXT, Markdown, CSV, LOG, and common image files; edit extracted text before speaking.
- Extract text and run OCR locally with PyMuPDF, python-docx, Pillow, and Tesseract.
- Synthesize with installed Windows SAPI voices offline, or discover Edge neural voices when online. No API key is required for Edge TTS.
- Preview speech, adjust voice settings, and save WAV or MP3 audio.
- Use the Windows 11 File Explorer **Convert to Speech** command for supported files.
- Choose local speech at any time. Online synthesis sends the text and selected voice/settings to the online service only after consent. Edge TTS is a community client for an online Microsoft Edge endpoint, not an official Microsoft developer API; service availability can change.

## Requirements

- Windows 10 (version 2004 or later) or Windows 11, x64
- .NET 8 SDK and 64-bit Python for development
- Tesseract OCR for image-based text extraction
- Internet access only for online voice discovery/synthesis and dependency downloads

The app and SAPI voices work offline. Provision the Python and Tesseract runtime for document extraction using `scripts/Setup-OfflineBackend.ps1`; see the script parameters below. Review [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) before redistributing.

## Build and test

Run these commands in PowerShell from the repository root:

```powershell
# Provision Python packages and local OCR assets
.\scripts\Setup-OfflineBackend.ps1 `
  -PythonExe 'C:\Python314\python.exe' `
  -TesseractSourcePath 'C:\Program Files\Tesseract-OCR'

# Run the .NET and Python test suites
dotnet test .\TriangulumSpeech.sln -c Release
& 'D:\TriangulumSpeech\python-runtime\python.exe' `
  -m unittest discover -s .\backend -p 'test_*.py' -v

# Publish the app and native Explorer extension to .build\publish
.\scripts\Build.ps1 -Configuration Release
```

The Python setup script downloads the pinned packages in `requirements.txt` and prepares OCR language data. SAPI synthesis tests require Windows and an installed voice; OCR tests may require local Tesseract data.

## Create and install an MSIX

Install the Windows SDK build tools, then build a signed development package in the repository root:

```powershell
.\scripts\Build-MSIX.ps1 -CreateDevelopmentCertificate
```

The script publishes to `.build\publish`, stages package contents under `.build\`, and creates `TriangulumSpeech-1.1.0.0.msix` with the matching `TriangulumSpeech-1.1.0.0-Dev.cer`. Existing 1.0.0 artifacts are left untouched. To replace an existing 1.1.0.0 package, pass `-Force`.

The development certificate is self-signed and intended only for testing. Inspect and trust it only on devices you control; the trust helper requires an elevated PowerShell:

```powershell
.\scripts\Trust-DevCertificate.ps1
.\scripts\Install-MSIX.ps1
```

For public distribution, sign the MSIX with a trusted publisher certificate. Do not distribute a private signing key.

## Project layout

- `src/TriangulumSpeech.App/` — WPF interface, speech services, and app assets
- `src/TriangulumShellExt/` — native C++ Explorer command
- `backend/` — Python extraction and Edge TTS adapters and tests
- `tests/TriangulumSpeech.Tests/` — .NET unit tests
- `Packaging/` and `scripts/` — MSIX manifest and build/setup/install helpers

## Privacy and limitations

File reading, text extraction, OCR, and SAPI synthesis run locally. Online voice discovery requires an internet connection; before the first online synthesis, the app requests consent to send the edited text, selected voice, and speech settings. Consent can be revoked in the app. Password-protected PDFs and legacy binary `.doc` files are not supported; extracted text is limited to 1,000,000 characters.
