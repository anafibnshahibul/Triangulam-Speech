using System.IO;
using System.Speech.Synthesis;
using NAudio.Lame;
using NAudio.Wave;

namespace TriangulumSpeech.Services;

public enum AudioOutputFormat { Mp3, Wav }

public sealed record LocalVoice(string Name, string DisplayName, string TwoLetterLanguage);
public sealed record OcrLanguage(string Code, string DisplayName, string TwoLetterLanguage);

public sealed class LocalSpeechService
{
    public const int MaximumCharacters = 1_000_000;

    public static IReadOnlyList<OcrLanguage> OcrLanguages { get; } = new[]
    {
        new OcrLanguage("eng", "English", "en"),
        new OcrLanguage("ben", "বাংলা · Bangla", "bn"),
        new OcrLanguage("spa", "Español · Spanish", "es"),
        new OcrLanguage("fra", "Français · French", "fr"),
        new OcrLanguage("jpn", "日本語 · Japanese", "ja"),
        new OcrLanguage("ara", "العربية · Arabic", "ar"),
        new OcrLanguage("chi_sim", "简体中文 · Chinese (Simplified)", "zh"),
        new OcrLanguage("chi_tra", "繁體中文 · Chinese (Traditional)", "zh"),
        new OcrLanguage("deu", "Deutsch · German", "de"),
        new OcrLanguage("ita", "Italiano · Italian", "it"),
        new OcrLanguage("por", "Português · Portuguese", "pt"),
        new OcrLanguage("rus", "Русский · Russian", "ru"),
        new OcrLanguage("hin", "हिन्दी · Hindi", "hi"),
        new OcrLanguage("kor", "한국어 · Korean", "ko"),
        new OcrLanguage("tha", "ไทย · Thai", "th"),
        new OcrLanguage("vie", "Tiếng Việt · Vietnamese", "vi")
    };

    public IReadOnlyList<LocalVoice> GetInstalledVoices()
    {
        using var synthesizer = new SpeechSynthesizer();
        return synthesizer.GetInstalledVoices()
            .Where(voice => voice.Enabled)
            .Select(voice => new LocalVoice(
                voice.VoiceInfo.Name,
                $"{voice.VoiceInfo.Name} · {voice.VoiceInfo.Culture.DisplayName}",
                voice.VoiceInfo.Culture.TwoLetterISOLanguageName))
            .OrderBy(voice => voice.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public static LocalVoice? FindVoiceForOcrLanguage(IReadOnlyList<LocalVoice> voices, string ocrLanguageCode)
    {
        var ocr = OcrLanguages.FirstOrDefault(l => string.Equals(l.Code, ocrLanguageCode, StringComparison.OrdinalIgnoreCase));
        if (ocr is null) return null;
        return voices.FirstOrDefault(v => string.Equals(v.TwoLetterLanguage, ocr.TwoLetterLanguage, StringComparison.OrdinalIgnoreCase));
    }

    public Task SynthesizeToFileAsync(
        string text,
        string voiceName,
        AudioOutputFormat format,
        string destination,
        IProgress<double>? progress,
        CancellationToken cancellationToken) =>
        SynthesizeToFileAsync(text, voiceName, format, destination, rate: 0, volume: 100, progress, cancellationToken);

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
            throw new InvalidOperationException("Select an installed Windows speech voice.");

        var destDir = Path.GetDirectoryName(Path.GetFullPath(destination));
        if (string.IsNullOrEmpty(destDir) || !Directory.Exists(destDir))
            throw new DirectoryNotFoundException($"Output folder does not exist: {destDir}");

        var chunks = TextChunker.SplitIntoChunks(normalized);
        var stagingOutput = Path.Combine(destDir, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        var chunkFiles = new List<string>(chunks.Count);

        try
        {
            var clampedRate = Math.Clamp(rate, -10, 10);
            var clampedVolume = Math.Clamp(volume, 10, 100);

            for (var i = 0; i < chunks.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var chunkWav = Path.Combine(Path.GetTempPath(), $"triangulum-chunk-{Guid.NewGuid():N}.wav");
                chunkFiles.Add(chunkWav);

                var chunkIndex = i;
                var chunkProgress = new Progress<double>(fraction =>
                {
                    var overall = ((chunkIndex + Math.Clamp(fraction, 0, 1)) / chunks.Count) * 0.85d;
                    progress?.Report(Math.Clamp(overall, 0, 0.85d));
                });

                await SynthesizeChunkToWavAsync(chunks[i], voiceName, clampedRate, clampedVolume, chunkWav, chunkProgress, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            await Task.Run(() =>
            {
                AssembleOutput(chunkFiles, format, stagingOutput, progress, cancellationToken);
            }, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(stagingOutput, destination, overwrite: true);
            progress?.Report(1d);
        }
        catch
        {
            TryDeleteFile(stagingOutput);
            throw;
        }
        finally
        {
            foreach (var chunkFile in chunkFiles)
            {
                TryDeleteFile(chunkFile);
            }
        }
    }

    private static async Task SynthesizeChunkToWavAsync(
        string chunkText,
        string voiceName,
        int rate,
        int volume,
        string wavPath,
        IProgress<double>? chunkProgress,
        CancellationToken cancellationToken)
    {
        using var synthesizer = new SpeechSynthesizer();
        synthesizer.SelectVoice(voiceName);
        synthesizer.Rate = rate;
        synthesizer.Volume = volume;
        synthesizer.SetOutputToWaveFile(wavPath);

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        synthesizer.SpeakProgress += (_, args) =>
        {
            var spoken = Math.Min(chunkText.Length, args.CharacterPosition + args.CharacterCount);
            chunkProgress?.Report(Math.Clamp(spoken / (double)Math.Max(1, chunkText.Length), 0, 1));
        };
        synthesizer.SpeakCompleted += (_, args) =>
        {
            if (args.Error is not null) completion.TrySetException(args.Error);
            else if (args.Cancelled) completion.TrySetCanceled(cancellationToken);
            else completion.TrySetResult();
        };

        using var registration = cancellationToken.Register(() =>
        {
            try { synthesizer.SpeakAsyncCancelAll(); }
            catch (ObjectDisposedException) { }
        });

        cancellationToken.ThrowIfCancellationRequested();
        synthesizer.SpeakAsync(chunkText);
        await completion.Task;
        cancellationToken.ThrowIfCancellationRequested();
        synthesizer.SetOutputToNull();
    }

    private static void AssembleOutput(
        IReadOnlyList<string> chunkWavFiles,
        AudioOutputFormat format,
        string stagingOutput,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        WaveFormat? targetFormat = null;
        WaveFileWriter? wavWriter = null;
        FileStream? mp3Output = null;
        LameMP3FileWriter? mp3Writer = null;

        try
        {
            var buffer = new byte[32 * 1024];
            for (var i = 0; i < chunkWavFiles.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var rawReader = new WaveFileReader(chunkWavFiles[i]);
                using var converter = rawReader.WaveFormat.Encoding == WaveFormatEncoding.Pcm
                    ? null
                    : WaveFormatConversionStream.CreatePcmStream(rawReader);
                WaveStream pcmStream = converter ?? rawReader;

                if (targetFormat is null)
                {
                    targetFormat = pcmStream.WaveFormat;
                    if (format == AudioOutputFormat.Wav)
                    {
                        wavWriter = new WaveFileWriter(stagingOutput, targetFormat);
                    }
                    else
                    {
                        mp3Output = new FileStream(stagingOutput, FileMode.Create, FileAccess.Write, FileShare.None);
                        mp3Writer = new LameMP3FileWriter(mp3Output, targetFormat, LAMEPreset.STANDARD);
                    }
                }

                using var resampled = pcmStream.WaveFormat.Equals(targetFormat)
                    ? null
                    : new MediaFoundationResampler(pcmStream, targetFormat);
                IWaveProvider source = resampled ?? (IWaveProvider)pcmStream;

                int bytesRead;
                while ((bytesRead = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (wavWriter is not null) wavWriter.Write(buffer, 0, bytesRead);
                    else mp3Writer!.Write(buffer, 0, bytesRead);
                }

                progress?.Report(0.85d + 0.14d * ((i + 1) / (double)chunkWavFiles.Count));
            }
        }
        finally
        {
            wavWriter?.Dispose();
            mp3Writer?.Dispose();
            mp3Output?.Dispose();
        }
    }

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
