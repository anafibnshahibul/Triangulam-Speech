using System.IO;
using System.Text.Json;

namespace TriangulumSpeech.Services;

public sealed class AppSettings
{
    public string OutputFolder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
    public bool SaveNextToSource { get; set; }
    public AudioOutputFormat Format { get; set; } = AudioOutputFormat.Mp3;
    public string SpeechEngine { get; set; } = "Sapi";
    public string? VoiceName { get; set; }
    public string? EdgeVoiceName { get; set; }
    public bool EdgeTextConsent { get; set; }
    public string OcrLanguage { get; set; } = "eng";
    public int SpeechRate { get; set; }
    public int SpeechVolume { get; set; } = 100;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TriangulumSpeech",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            var path = SettingsPath;
            if (!File.Exists(path)) return new AppSettings();
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json);
            if (loaded is null) return new AppSettings();
            if (string.IsNullOrWhiteSpace(loaded.OutputFolder) || !Directory.Exists(loaded.OutputFolder))
                loaded.OutputFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (string.IsNullOrWhiteSpace(loaded.OcrLanguage))
                loaded.OcrLanguage = "eng";
            if (!string.Equals(loaded.SpeechEngine, "Edge", StringComparison.OrdinalIgnoreCase))
                loaded.SpeechEngine = "Sapi";
            loaded.SpeechRate = Math.Clamp(loaded.SpeechRate, -10, 10);
            loaded.SpeechVolume = Math.Clamp(loaded.SpeechVolume, 10, 100);
            return loaded;
        }
        catch (Exception ex)
        {
            App.Log.Error("Failed to load user settings; using defaults", ex);
            return new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            var path = SettingsPath;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch (Exception ex)
        {
            App.Log.Error("Failed to save user settings", ex);
        }
    }
}
