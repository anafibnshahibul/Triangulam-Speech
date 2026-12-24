using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace TriangulumSpeech.Services;

public sealed class PythonTextExtractor
{
    public static readonly IReadOnlyList<string> SupportedExtensions =
    [
        ".txt", ".md", ".log", ".csv",
        ".pdf", ".docx",
        ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".tif", ".tiff"
    ];

    public static bool IsSupportedFile(string path)
    {
        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) &&
               SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<string> ExtractAsync(string filePath, string ocrLanguage, CancellationToken cancellationToken)
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "backend", "extract_text.py");
        if (!File.Exists(scriptPath))
            throw new FileNotFoundException("The Python extraction backend is missing. Repair or reinstall Triangulum Speech.", scriptPath);

        var python = ResolvePythonPath();
        var startInfo = new ProcessStartInfo
        {
            FileName = python,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };
        startInfo.ArgumentList.Add("-X");
        startInfo.ArgumentList.Add("utf8");
        startInfo.ArgumentList.Add(scriptPath);
        startInfo.ArgumentList.Add(Path.GetFullPath(filePath));
        startInfo.Environment["PYTHONUTF8"] = "1";
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        var tesseract = ResolveTesseractPath();
        if (!string.IsNullOrWhiteSpace(tesseract))
        {
            startInfo.Environment["TRIANGULUM_TESSERACT_EXE"] = tesseract;
            var existingTessData = Environment.GetEnvironmentVariable("TESSDATA_PREFIX");
            if (string.IsNullOrWhiteSpace(existingTessData) || !Directory.Exists(existingTessData))
            {
                var adjacentData = Path.Combine(Path.GetDirectoryName(tesseract) ?? string.Empty, "tessdata");
                if (Directory.Exists(adjacentData))
                    startInfo.Environment["TESSDATA_PREFIX"] = adjacentData;
                else if (Directory.Exists(@"D:\TriangulumSpeech\Tesseract-OCR\tessdata"))
                    startInfo.Environment["TESSDATA_PREFIX"] = @"D:\TriangulumSpeech\Tesseract-OCR\tessdata";
            }
        }

        startInfo.Environment["TRIANGULUM_OCR_LANG"] = string.IsNullOrWhiteSpace(ocrLanguage) ? "eng" : ocrLanguage;

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Could not start the Python text-extraction process.");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException(
                "Python 3 is required for local extraction. Run scripts\\Setup-OfflineBackend.ps1, or set TRIANGULUM_PYTHON_EXE to python.exe.",
                ex);
        }

        using var registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
        });

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var output = await outputTask;
        var error = await errorTask;

        if (process.ExitCode != 0)
        {
            var detail = ParseError(output) ?? error.Trim();
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail)
                ? "Text extraction failed. Check the local Python and Tesseract setup."
                : detail);
        }
        return ParseText(output);
    }

    public static string ResolvePythonPath()
    {
        var configured = Environment.GetEnvironmentVariable("TRIANGULUM_PYTHON_EXE");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (File.Exists(configured)) return configured;
            throw new FileNotFoundException($"Configured TRIANGULUM_PYTHON_EXE was not found: {configured}", configured);
        }

        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "python-runtime", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, "python-env", "Scripts", "python.exe"),
            @"D:\TriangulumSpeech\python-runtime\python.exe",
            @"D:\TriangulumSpeech\venv\Scripts\python.exe"
        };
        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = dir.Trim().Trim('"');
            if (string.IsNullOrEmpty(trimmed)) continue;
            // Skip Microsoft Store python.exe reparse-point aliases in WindowsApps.
            if (trimmed.Contains(@"Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase)) continue;

            var candidate = Path.Combine(trimmed, "python.exe");
            if (IsUsableExecutable(candidate)) return candidate;
        }

        throw new InvalidOperationException(
            "Local Python extraction runtime was not found. Run scripts\\Setup-OfflineBackend.ps1 or set TRIANGULUM_PYTHON_EXE.");
    }

    public static string ResolvePythonPathForOnlineSpeech()
    {
        var onlinePython = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TriangulumSpeech", "online-venv", "Scripts", "python.exe");
        return File.Exists(onlinePython) ? onlinePython : ResolvePythonPath();
    }

    public static string ResolvePythonPathForVenvSetup()
    {
        var configured = Environment.GetEnvironmentVariable("TRIANGULUM_PYTHON_EXE");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (File.Exists(configured)) return configured;
            throw new FileNotFoundException($"Configured TRIANGULUM_PYTHON_EXE was not found: {configured}", configured);
        }

        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "python-env", "Scripts", "python.exe"),
            @"D:\TriangulumSpeech\venv\Scripts\python.exe"
        };
        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = dir.Trim().Trim('"');
            if (string.IsNullOrEmpty(trimmed) ||
                trimmed.Contains(@"Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase))
                continue;

            var candidate = Path.Combine(trimmed, "python.exe");
            if (IsUsableExecutable(candidate)) return candidate;
        }

        return ResolvePythonPath();
    }

    public static string? ResolveTesseractPath()
    {
        var configured = Environment.GetEnvironmentVariable("TRIANGULUM_TESSERACT_EXE");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;

        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Tesseract-OCR", "tesseract.exe"),
            @"D:\TriangulumSpeech\Tesseract-OCR\tesseract.exe",
            @"C:\Program Files\Tesseract-OCR\tesseract.exe",
            @"C:\Program Files (x86)\Tesseract-OCR\tesseract.exe"
        };
        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim().Trim('"'), "tesseract.exe");
            if (IsUsableExecutable(candidate)) return candidate;
        }

        return null;
    }

    private static bool IsUsableExecutable(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static string ParseText(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            return text.GetString() ?? string.Empty;
        throw new InvalidDataException("The Python backend returned no extracted text.");
    }

    public static string? ParseError(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("error", out var error) ? error.GetString() : null;
        }
        catch (JsonException) { return null; }
    }
}
