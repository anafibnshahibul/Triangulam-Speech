# Repository Guidelines

## Project Structure & Modules

- `src/TriangulumSpeech.App/` contains the .NET 8 WPF application, UI, services, and icon assets.
- `backend/` contains the Python document/image text extractor and its unit tests.
- `tests/TriangulumSpeech.Tests/` contains the xUnit tests for the C# application.
- `src/TriangulumShellExt/` contains the native Windows Explorer shell extension.
- `Packaging/` holds the MSIX manifest; `scripts/` contains setup, build, install, and context-menu scripts.

## Build, Test & Development

Run commands from the repository root in PowerShell on Windows:

```powershell
dotnet test .\TriangulumSpeech.sln -c Release
python -m unittest discover -s .\backend -p 'test_*.py' -v
.\scripts\Build.ps1
```

The test commands run the xUnit and Python suites. `Build.ps1` publishes the app; provision required Python/Tesseract assets first with `.\scripts\Setup-OfflineBackend.ps1` as described in `README.md`.

## Coding Style

Follow surrounding code; no formatter or linter configuration is defined. Use four-space indentation, nullable-aware C#, PascalCase for C# types and members, and camelCase for locals and parameters. Python uses four-space indentation and `snake_case`. Keep UI changes consistent between XAML and code-behind, and keep extraction behavior in the Python backend.

## Testing Guidelines

Add C# tests under `tests/TriangulumSpeech.Tests/` using `*Tests.cs` and xUnit. Add backend tests in `backend/` named `test_*.py` using `unittest`. Cover success and error cases, especially document ordering, OCR fallback, and unsupported files. No coverage threshold is specified. Speech tests may require Windows SAPI and installed voices.

## Commits & Pull Requests

Git history is unavailable in this checkout, so established commit conventions cannot be confirmed. Use a concise imperative subject (for example, `Handle encrypted PDF errors`). PRs should explain behavior and testing, link relevant issues, and include screenshots for UI changes. Call out setup, packaging, or signing impacts.

## Configuration & Generated Files

Keep Python dependencies pinned in `requirements.txt`. Do not commit private signing keys, local runtime/model downloads, or build output (`bin/`, `obj/`, `__pycache__/`); conversion and speech should remain local and offline.
