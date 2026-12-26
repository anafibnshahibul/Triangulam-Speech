<div align="center">
  <img src=".github/assets/triangulum-speech-icon.png" alt="Triangulum Speech icon" width="128" />

  # Triangulum Speech

  **Turn documents, images, and typed text into natural audio on Windows and Linux.**

  [![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)](#requirements)
  [![Debian](https://img.shields.io/badge/Debian%20%2F%20Ubuntu-.deb-A81D33?logo=debian&logoColor=white)](#debian-and-ubuntu)
  [![.NET](https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet&logoColor=white)](#build-from-source)
  [![Architecture](https://img.shields.io/badge/Architecture-x64-5C2D91)](#requirements)
  [![Privacy](https://img.shields.io/badge/Privacy-Local%20Processing%20%2B%20Online%20TTS-2E7D32)](#privacy)

  <a href="https://github.com/anafibnshahibul/Triangulam-Speech/releases/latest">
    <img src="https://img.shields.io/badge/Download%20for%20Windows-0078D4?style=for-the-badge&logo=windows&logoColor=white" alt="Download the latest Windows release">
  </a>
  &nbsp;&nbsp;
  <a href="#debian-and-ubuntu">
    <img src="https://img.shields.io/badge/Download%20for%20Debian-A81D33?style=for-the-badge&logo=debian&logoColor=white" alt="Download for Debian and Ubuntu">
  </a>
  &nbsp;&nbsp;
  <a href="#build-from-source">
    <img src="https://img.shields.io/badge/View%20Source-24292F?style=for-the-badge&logo=github&logoColor=white" alt="Build from source">
  </a>
</div>

---

## Why Triangulum Speech?

Triangulum Speech is a desktop app for converting written content into audio. It has a
native Windows WPF app and a separate Linux Avalonia app, both using local document
extraction with optional online neural voices. File processing stays on your device;
Linux speech synthesis uses Edge TTS online.

## Highlights

| | |
|:--|:--|
| **Document support** | Import PDF, DOCX, TXT, Markdown, CSV, and LOG files. |
| **Image OCR** | Extract text from JPG, JPEG, PNG, BMP, WEBP, TIFF, and TIF files. |
| **Text editor** | Review and edit extracted text before generating audio. |
| **Voice choice** | Use installed Windows SAPI voices or optional Microsoft Edge neural voices. Linux uses Edge neural voices. |
| **Audio export** | Preview speech and save output as WAV or MP3. |
| **Linux package** | Install the Debian/Ubuntu x64 `.deb` package from the latest release. |
| **Explorer integration** | Open supported files directly from the Windows context menu. |
| **Local-first privacy** | Extraction and OCR run locally; Linux speech synthesis requires Edge TTS online. |

## Supported formats

| Documents | Images | Audio output |
|:--|:--|:--|
| PDF, DOCX, TXT, MD, CSV, LOG | JPG, JPEG, PNG, BMP, WEBP, TIF, TIFF | WAV, MP3 |

> Password-protected PDFs and legacy `.doc` files are not supported. Extracted text is
> limited to 1,000,000 characters.

## Installation

### Debian and Ubuntu

The latest release includes a Debian/Ubuntu x64 `.deb` package.

1. Download `triangulum-speech_*_linux-x64.deb` from the [latest release](https://github.com/anafibnshahibul/Triangulam-Speech/releases/latest).
2. Install it from the directory where you downloaded it:

   ```bash
   sudo apt install ./triangulum-speech_*_linux-x64.deb
   ```

3. Set up the Python extraction and Edge TTS backend (internet access is required):

   ```bash
   /opt/triangulum-speech/setup-backend.sh
   ```

The Linux app uses online Edge voices and does not include an offline speech engine.
See [`scripts/linux/README.md`](scripts/linux/README.md) for build instructions.

### Windows package

1. Open the [latest release](https://github.com/anafibnshahibul/Triangulam-Speech/releases/latest).
2. Download the `.msix` package and its development certificate, when a certificate is included.
3. Trust the development certificate only on your own machine, then install the package.

Development certificates are intended for testing and are not a substitute for a trusted
publisher certificate. Distribution builds should use a certificate issued to the publisher.

<details>
<summary><strong>Install an unsigned or development MSIX from PowerShell</strong></summary>

Run as a development machine administrator:

```powershell
.\scripts\Trust-DevCertificate.ps1
.\scripts\Install-MSIX.ps1
```

</details>

## Requirements

**Windows**

- Windows 10 version 2004 or later, or Windows 11
- x64 processor
- [Tesseract OCR](https://github.com/tesseract-ocr/tesseract) for image-based extraction
- Internet access only for optional neural voices and setup dependencies

**Debian/Ubuntu**

- x64 system and the Debian package's dependencies (`python3`, `python3-venv`, `tesseract-ocr`, and `ffmpeg`)
- Internet access to install the Python backend and use Edge neural voices

For source builds, install:

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- 64-bit Python 3.11 or newer

## Quick start

1. Launch **Triangulum Speech**.
2. Open a document or image, or enter text directly.
3. Review the extracted text.
4. Select a SAPI or Edge neural voice.
5. Preview the result and adjust speed or volume.
6. Save the finished audio as WAV or MP3.

On Windows, process a file from Explorer by right-clicking it and choosing
**Convert to Speech**.

## Edge neural voices

Edge neural voices are optional and remain visible in the voice selector. The app keeps
their dependency in a separate per-user environment under
`%LOCALAPPDATA%\TriangulumSpeech`.

- Installing Edge TTS requires internet access.
- Voice discovery requires internet access.
- On Windows, the app asks for explicit permission before first synthesis; edited text
  and voice settings are sent only after consent.
- On Linux, clicking **Create audio** sends the text and selected voice to the online
  Edge TTS service. Linux has no offline speech engine.
- Edge TTS is a community client for an online Microsoft Edge endpoint; it is not an
  official Microsoft developer API.

On Windows, you can revoke future consent in the app. Service availability can vary by
region and network.

## Build from source

Windows build commands below run in PowerShell from the repository root.

### 1. Provision the offline backend

```powershell
.\scripts\Setup-OfflineBackend.ps1 `
  -PythonExe 'C:\Python314\python.exe' `
  -TesseractSourcePath 'C:\Program Files\Tesseract-OCR'
```

This installs the extraction dependencies and local OCR assets. Edge TTS is not included
in the offline backend and is installed only when you request it in the app.

### 2. Run tests

```powershell
dotnet test .\TriangulumSpeech.sln -c Release
python -m unittest discover -s .\backend -p 'test_*.py' -v
```

SAPI synthesis tests require Windows and an installed voice. OCR tests may require local
Tesseract language data.

### 3. Publish or package

```powershell
# Publish the application and native Explorer extension
.\scripts\Build.ps1 -Configuration Release

# Create a development MSIX package
.\scripts\Build-MSIX.ps1 -CreateDevelopmentCertificate
```

Published files are written to `.build\publish`. The MSIX build stages files under
`.build\msix-stage` and creates a development package in the repository root.

For Debian/Ubuntu builds, see [`scripts/linux/README.md`](scripts/linux/README.md).

## Project structure

| Path | Purpose |
|:--|:--|
| [`src/TriangulumSpeech.App/`](src/TriangulumSpeech.App/) | WPF UI, speech services, and application assets |
| [`src/TriangulumSpeech.Linux/`](src/TriangulumSpeech.Linux/) | Avalonia-based Linux desktop app |
| [`src/TriangulumShellExt/`](src/TriangulumShellExt/) | Native Windows Explorer context-menu integration |
| [`backend/`](backend/) | Python document extraction and Edge TTS adapter |
| [`tests/TriangulumSpeech.Tests/`](tests/TriangulumSpeech.Tests/) | C# xUnit tests |
| [`scripts/`](scripts/) | Setup, Windows build/install, and Linux packaging helpers |
| [`Packaging/`](Packaging/) | MSIX package manifest |

## Privacy

- File reading, text extraction, OCR, and Windows SAPI synthesis stay local.
- Edge voice discovery contacts the online voice service.
- Windows Edge synthesis sends edited text and voice settings only after consent.
- Linux sends text to Edge TTS when synthesis is requested and does not provide an
  offline voice engine.
- Private signing keys and local runtime/model downloads are not committed.
- Do not distribute private signing credentials.

## Contributing

Contributions are welcome. Before submitting a pull request:

1. Keep changes focused and consistent with the existing C# and Python style.
2. Add or update relevant tests.
3. Run the C# and Python test suites.
4. For UI changes, include a screenshot or short recording.
5. Document setup, packaging, or signing impacts when applicable.
