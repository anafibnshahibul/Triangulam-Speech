using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using NAudio.Wave;

namespace TriangulumSpeech.Services;

public sealed record OnlineVoice(string ShortName, string Name, string Locale, string Gender)
{
    public string DisplayName => $"{ShortName} · {Locale} · {Gender}";
}

public sealed class OnlineSpeechService
{
    private const int MaximumCharacters = LocalSpeechService.MaximumCharacters;

    public async Task<IReadOnlyList<OnlineVoice>> GetVoicesAsync(CancellationToken cancellationToken)
    {
        var result = await RunBackendAsync(["--list-voices"], inputJson: null, cancellationToken);
        using var document = JsonDocument.Parse(result);
        if (!document.RootElement.TryGetProperty("voices", out var voicesElement) ||
            voicesElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The online speech backend returned an invalid voice list.");
        }

        return voicesElement.EnumerateArray()
            .Select(element => new OnlineVoice(
                ReadString(element, "short_name"),
                ReadString(element, "name"),
                ReadString(element, "locale"),
                ReadString(element, "gender")))
            .Where(voice => !string.IsNullOrWhiteSpace(voice.ShortName))
            .OrderBy(voice => voice.Locale, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(voice => voice.ShortName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public async Task SynthesizeToFileAsync(
        string text,
        string voiceName,
        AudioOutputFormat format,
        string destination,
        int rate,
        int volume,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        var normalized = TextChunker.NormalizeForSpeech(text);
        if (string.IsNullOrWhiteSpace(normalized))
            throw new InvalidOperationException("There is no text to speak.");
        if (normalized.Length > MaximumCharacters)
            throw new InvalidOperationException($"This document contains more than {MaximumCharacters:N0} characters. Split the document and try again.");
        if (string.IsNullOrWhiteSpace(voiceName))
            throw new InvalidOperationException("Select an online neural voice.");

        var destinationFullPath = Path.GetFullPath(destination);
        var destinationDirectory = Path.GetDirectoryName(destinationFullPath);
        if (string.IsNullOrWhiteSpace(destinationDirectory) || !Directory.Exists(destinationDirectory))
            throw new DirectoryNotFoundException($"Output folder does not exist: {destinationDirectory}");

        var stagingPath = Path.Combine(
            destinationDirectory,
            $".{Path.GetFileName(destinationFullPath)}.{Guid.NewGuid():N}.tmp");
        var mp3Path = Path.Combine(Path.GetTempPath(), $"triangulum-edge-{Guid.NewGuid():N}.mp3");

        try
        {
            var request = JsonSerializer.Serialize(new
            {
                text = normalized,
                voice = voiceName,
                rate_percent = Math.Clamp(rate * 5, -50, 50),
                volume_percent = Math.Clamp(volume - 100, -80, 0)
            });
            progress?.Report(0.05);
            await RunBackendAsync(["--synthesize", mp3Path], request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(0.8);

            if (format == AudioOutputFormat.Mp3)
            {
                File.Copy(mp3Path, stagingPath, overwrite: true);
            }
            else
            {
                await ConvertMp3ToWavAsync(mp3Path, stagingPath, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(stagingPath, destinationFullPath, overwrite: true);
            progress?.Report(1);
        }
        catch
        {
            TryDeleteFile(stagingPath);
            throw;
        }
        finally
        {
            TryDeleteFile(mp3Path);
        }
    }

    private static async Task ConvertMp3ToWavAsync(
        string sourcePath,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var reader = new MediaFoundationReader(sourcePath);
            using var writer = new WaveFileWriter(destinationPath, reader.WaveFormat);
            var buffer = new byte[32 * 1024];
            int bytesRead;
            while ((bytesRead = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.Write(buffer, 0, bytesRead);
            }
        }, cancellationToken);
    }

    private static async Task<string> RunBackendAsync(
        IReadOnlyList<string> arguments,
        string? inputJson,
        CancellationToken cancellationToken)
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "backend", "edge_tts_backend.py");
        if (!File.Exists(scriptPath))
            throw new FileNotFoundException("The online speech backend is missing. Repair or reinstall Triangulum Speech.", scriptPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = PythonTextExtractor.ResolvePythonPathForOnlineSpeech(),
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardInput = inputJson is not null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add("-X");
        startInfo.ArgumentList.Add("utf8");
        startInfo.ArgumentList.Add(scriptPath);
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        startInfo.Environment["PYTHONUTF8"] = "1";
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Could not start the online speech backend.");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException(
                "The Python speech runtime is unavailable. Run scripts\\Setup-OfflineBackend.ps1.",
                ex);
        }

        using var registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
        });

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        if (inputJson is not null)
        {
            await process.StandardInput.WriteAsync(inputJson.AsMemory(), cancellationToken);
            await process.StandardInput.FlushAsync(cancellationToken);
            process.StandardInput.Close();
        }

        await process.WaitForExitAsync(cancellationToken);
        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            var detail = PythonTextExtractor.ParseError(output) ?? error.Trim();
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail)
                ? "Online speech failed. Check your internet connection and try again."
                : detail);
        }

        return output;
    }

    private static string ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException ex)
        {
            App.Log.Error($"Could not delete temporary audio file: {path}", ex);
        }
    }
}
