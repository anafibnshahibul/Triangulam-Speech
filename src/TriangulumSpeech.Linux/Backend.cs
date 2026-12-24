using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TriangulumSpeech.Linux;

internal static class PythonBackend
{
    public static async Task<string> ExtractAsync(string path, CancellationToken token)
    {
        var result = await RunAsync("extract_text.py", [path], null, token);
        using var json = JsonDocument.Parse(result);
        return json.RootElement.GetProperty("text").GetString() ?? string.Empty;
    }

    public static string PythonPath
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("TRIANGULUM_PYTHON_EXE");
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;
            var data = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var venv = Path.Combine(data, ".local", "share", "triangulum-speech", ".venv", "bin", "python3");
            if (File.Exists(venv)) return venv;
            return "python3";
        }
    }

    public static async Task<string> RunAsync(string script, IReadOnlyList<string> args, string? input, CancellationToken token)
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "backend", script);
        if (!File.Exists(scriptPath)) throw new FileNotFoundException("The Python backend is missing.", scriptPath);
        var info = new ProcessStartInfo(PythonPath) { WorkingDirectory = AppContext.BaseDirectory, UseShellExecute = false, RedirectStandardInput = input is not null, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        info.ArgumentList.Add(scriptPath);
        foreach (var arg in args) info.ArgumentList.Add(arg);
        info.Environment["PYTHONUTF8"] = "1";
        info.Environment["PYTHONIOENCODING"] = "utf-8";
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start Python.");
        if (input is not null) { await process.StandardInput.WriteAsync(input.AsMemory(), token); process.StandardInput.Close(); }
        using var registration = token.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch { } });
        var output = await process.StandardOutput.ReadToEndAsync(token);
        var error = await process.StandardError.ReadToEndAsync(token);
        await process.WaitForExitAsync(token);
        if (process.ExitCode != 0)
        {
            try { using var json = JsonDocument.Parse(output); if (json.RootElement.TryGetProperty("error", out var detail)) throw new InvalidOperationException(detail.GetString()); } catch (JsonException) { }
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "The Python backend failed." : error.Trim());
        }
        return output;
    }
}

internal enum AudioOutputFormat { Mp3, Wav }
internal sealed record OnlineVoice(string ShortName, string Name, string Locale, string Gender)
{
    public override string ToString() => $"{ShortName} · {Locale} · {Gender}";
}

internal sealed class EdgeSpeechService
{
    public async Task<IReadOnlyList<OnlineVoice>> GetVoicesAsync(CancellationToken token)
    {
        var result = await PythonBackend.RunAsync("edge_tts_backend.py", ["--list-voices"], null, token);
        using var json = JsonDocument.Parse(result);
        return json.RootElement.GetProperty("voices").EnumerateArray().Select(x => new OnlineVoice(x.GetProperty("short_name").GetString() ?? "", x.GetProperty("name").GetString() ?? "", x.GetProperty("locale").GetString() ?? "", x.GetProperty("gender").GetString() ?? "")).Where(x => x.ShortName.Length > 0).ToArray();
    }

    public async Task SynthesizeToFileAsync(string text, string voice, AudioOutputFormat format, string destination, CancellationToken token)
    {
        var temp = Path.Combine(Path.GetTempPath(), $"triangulum-{Guid.NewGuid():N}.mp3");
        try
        {
            var input = JsonSerializer.Serialize(new { text, voice, rate_percent = 0, volume_percent = 0 });
            await PythonBackend.RunAsync("edge_tts_backend.py", ["--synthesize", temp], input, token);
            if (format == AudioOutputFormat.Mp3) File.Copy(temp, destination, true);
            else await ConvertToWavAsync(temp, destination, token);
        }
        finally { try { File.Delete(temp); } catch { } }
    }

    private static async Task ConvertToWavAsync(string source, string destination, CancellationToken token)
    {
        var info = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true };
        info.ArgumentList.Add("-y"); info.ArgumentList.Add("-i"); info.ArgumentList.Add(source); info.ArgumentList.Add("-vn"); info.ArgumentList.Add(destination);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("ffmpeg is required for WAV output. Install it with: sudo apt install ffmpeg");
        await process.WaitForExitAsync(token);
        if (process.ExitCode != 0) throw new InvalidOperationException("ffmpeg could not convert the MP3 output to WAV.");
    }
}
