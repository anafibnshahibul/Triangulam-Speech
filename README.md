# Triangulum Speech 1.0.0

**Created by Anaf Ibn Shahibul**

Triangulum Speech is a Windows 10/11 WPF desktop application that extracts text from TXT, MD, LOG, CSV, PDF (both searchable and scanned/image-only via OCR), DOCX, and images, then synthesizes speech locally. Conversion has no API key, cloud TTS, upload, telemetry, or network dependency. Setup may download free Python packages, Tesseract language data and SDK tooling; those stay local for offline conversion.

## Architecture

```text
Explorer right-click verb (Windows 11 IExplorerCommand + classic fallback) or WPF file picker
            │ file path argument
            ▼
TriangulumSpeech.exe (C# / .NET 8 / WPF, single-instance)
 ├─ PythonTextExtractor.cs ─ starts Python with an argument list (no shell)
 │   └─ backend/extract_text.py
 │       ├─ Plain text (.txt, .md, .log, .csv)
 │       ├─ PyMuPDF PDF extraction + automatic per-page Tesseract OCR fallback for scanned PDFs
 │       ├─ python-docx paragraphs & tables in document order
 │       └─ Pillow (EXIF transpose, alpha composite, upscaling) + pytesseract -> local Tesseract
 ├─ TextChunker.cs -> Unicode ligature cleanup & sentence/paragraph chunking
 ├─ LocalSpeechService.cs -> Windows System.Speech/SAPI (rate/volume) -> WAV / local MP3
 ├─ AudioPreview.cs -> WPF MediaPlayer (clean file-handle release)
 ├─ AppSettings.cs -> %LOCALAPPDATA%\TriangulumSpeech\settings.json
 └─ AppLog.cs -> %LOCALAPPDATA%\TriangulumSpeech\Logs
```

The Python backend emits one UTF-8 JSON object (`{"text":"..."}` or `{"error":"..."}`). TTS is performed directly by Windows SAPI. The UI provides an editable extracted-text preview, file-name and output-folder controls (including saving next to the source file), installed voice, speech speed/volume and OCR language choices, WAV/MP3 output, progress, cancellation, and audio preview.

## Languages

Image OCR offers English (`eng`), Bangla (`ben`), Spanish (`spa`), French (`fra`), Japanese (`jpn`), Arabic (`ara`), Simplified Chinese (`chi_sim`), Traditional Chinese (`chi_tra`), German (`deu`), Italian (`ita`), Portuguese (`por`), Russian (`rus`), Hindi (`hin`), Korean (`kor`), Thai (`tha`) and Vietnamese (`vie`). Setup installs these free Tesseract models to D:. Add more by language code.

Speech voices are discovered from Windows SAPI at launch. Install the desired Windows language/Speech feature under **Settings → Time & language → Language & region**; available voices depend on the user's Windows edition. If Windows has no local SAPI voice for a language (Bangla may not be available on some installations), install a compatible licensed offline SAPI voice. The app does not silently substitute languages or call an online service.

## Setup and build (runtime/build assets on D:)

Requirements: Windows 10 2004+ or Windows 11, .NET 8 SDK, Python 3 64-bit, PowerShell and (for MSIX) Microsoft's Windows SDK tools. A first setup needs internet to fetch the packages/models; conversion runs offline afterward.

1. Install Python. Install the free UB Mannheim Tesseract Windows build to `D:\TriangulumSpeech\Tesseract-OCR` (or install elsewhere and let the setup script copy its folder).
2. In PowerShell from the repository root:

   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass
   .\scripts\Setup-OfflineBackend.ps1 -PythonExe 'C:\Python314\python.exe' -TesseractSourcePath 'C:\Program Files\Tesseract-OCR'
   ```

   Omit the arguments if Python and Tesseract are discoverable. This provisions `D:\TriangulumSpeech\venv`, a relocatable `python-runtime`, local OCR models, and pinned libraries from `requirements.txt`. Default OCR codes: `eng ben spa fra jpn ara chi_sim chi_tra deu ita por rus hin kor tha vie`. Select a smaller list with `-Languages @('eng','ben','spa','fra','jpn','ara','chi_sim')`.
3. Test and publish:

   ```powershell
   $env:NUGET_PACKAGES = 'D:\NuGet\Packages'
   dotnet test .\TriangulumSpeech.sln -c Release
   & 'D:\TriangulumSpeech\python-runtime\python.exe' -m unittest discover -s .\backend -p 'test_*.py' -v
   .\scripts\Build.ps1
   ```

   The self-contained win-x64 app is `D:\TriangulumSpeech\publish\TriangulumSpeech.exe`. The script backend is published under `backend\extract_text.py`. Both the unpackaged app and MSIX resolve the separately provisioned local runtime at `D:\TriangulumSpeech\venv` and Tesseract under `D:\TriangulumSpeech\Tesseract-OCR`. Provision those on every target PC with `Setup-OfflineBackend.ps1`. Environment overrides: `TRIANGULUM_PYTHON_EXE` and `TRIANGULUM_TESSERACT_EXE`.
4. Launch the app, choose a local Windows voice, OCR language (images), output format/name/location and **Create audio**. Preview the generated file.

Python packages are pinned in `requirements.txt`: PyMuPDF, python-docx, pytesseract and Pillow. No Coqui checkpoint, voice cloning, subscription, API key or cloud account is used. Provision the runtimes/models before moving a target PC offline.

## Explorer right-click integration

Register a current-user menu verb (no administrator rights):

```powershell
.\scripts\Register-ContextMenu.ps1 -AppPath 'D:\TriangulumSpeech\publish\TriangulumSpeech.exe'
```

For `.txt`, `.md`, `.log`, `.csv`, `.pdf`, `.docx`, `.jpg`, `.jpeg`, `.png`, `.bmp`, `.webp`, `.tif` and `.tiff`, the MSIX package registers a Windows 11 `IExplorerCommand` shell extension (`TriangulumShellExt.dll`) via `desktop4:FileExplorerContextMenus` so **Convert to Speech (Offline)** appears directly in the primary Windows 11 right-click menu. In addition, `scripts\Register-ContextMenu.ps1` registers the classic registry verb with `Position = Top` beneath `HKCU\Software\Classes\SystemFileAssociations\<extension>\shell\TriangulumSpeech.ConvertToSpeech` for unpackaged builds or the legacy **Show more options** menu. Unregister the classic verb with `scripts\Unregister-ContextMenu.ps1`.

## MSIX packaging and install

`Packaging\Package.appxmanifest` defines package identity `TriangulumSpeech`, version `1.0.0.0`, publisher `CN=Anaf Ibn Shahibul`, full-trust desktop entry and app display name. The MSIX contains the desktop app and Python extraction script; Python, Tesseract and language data are provisioned locally at the D: paths above and are deliberately not copied into the package. Run backend setup on each target before using image/document extraction. Package and publisher metadata are set in `scripts\Build-MSIX.ps1`. For a test-signed development MSIX:

```powershell
.\scripts\Setup-MSIXTools.ps1
.\scripts\Build.ps1
.\scripts\Build-MSIX.ps1 -CreateDevelopmentCertificate
# In an Administrator PowerShell, trust only this development certificate:
.\scripts\Trust-DevCertificate.ps1
# Then return to a normal PowerShell:
.\scripts\Install-MSIX.ps1
.\scripts\Register-Packaged-ContextMenu.ps1
```

The MSIX and public development certificate land in `D:\TriangulumSpeech\msix`. The development private key stays in the current user's certificate store; only the public CER is exported. Windows package deployment requires the test certificate in **Local Computer → Trusted Root Certification Authorities** and **Local Computer → Trusted People**. The included `Trust-DevCertificate.ps1` requires Administrator privileges and validates the expected subject before importing it into both stores. This grants development-certificate trust on that PC: use only for your own test build, and remove the test certificate after testing. Self-signed certificates are for development devices only; production requires the publisher's trusted code-signing certificate and matching package identity, version increments, dependency/license review and clean-machine validation.

`Install-MSIX.ps1` offers a drive/volume selection when Windows has multiple registered app package volumes. To select a drive noninteractively, run `scripts\Install-MSIX.ps1 -InstallDrive 'D:\'`. MSIX cannot install to an arbitrary chosen folder: Windows owns the protected `WindowsApps` folder on the selected volume. Register the packaged context command with `scripts\Register-Packaged-ContextMenu.ps1`. On Windows 11, classic registry verbs may appear under **Show more options**; this is Windows Explorer's legacy context-menu location. Restart Explorer/sign out and in if the menu cache is stale. Remove the context verb before uninstall with `scripts\Unregister-ContextMenu.ps1`; uninstall via `scripts\Uninstall-MSIX.ps1`.

## Tests, limitations and release notes

- C# tests cover text chunking/normalization, Python JSON response & file-support checks, and local SAPI WAV/MP3 synthesis (including multi-chunk, rate, and volume). Python tests cover TXT, searchable PDF, scanned image-only PDF OCR, hybrid PDF, DOCX reading-order paragraphs/tables, transparent/dark/rotated/WEBP/multi-page TIFF OCR, and unsupported/encrypted files.
- OCR requires the selected local Tesseract `.traineddata` model (`Setup-OfflineBackend.ps1`). Password-protected PDFs and legacy binary `.doc` files are rejected with clear guidance.
- Input is limited to 100 MB and extracted text to 1,000,000 characters. Temporary audio cleanup is attempted. Errors are shown to users and logged locally.
- SAPI voice packs are supplied/licensed by Windows or the voice provider and aren't redistributed here. Review upstream licenses for Python packages, Tesseract and `.traineddata` before bundling.
- This project builds and has automated unit/integration tests. Validate real audio hardware/voice availability, MSIX signing/install, context menu and offline setup on a clean production Windows image before broad distribution.
