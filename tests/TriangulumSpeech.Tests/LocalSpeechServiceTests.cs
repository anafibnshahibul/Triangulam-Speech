using System.IO;
using TriangulumSpeech.Services;
using Xunit;

namespace TriangulumSpeech.Tests;

public sealed class LocalSpeechServiceTests
{
    [Fact]
    public void InstalledVoiceEnumerationIsLocalAndNonNull()
    {
        var voices = new LocalSpeechService().GetInstalledVoices();
        Assert.NotNull(voices);
        Assert.All(voices, voice => Assert.False(string.IsNullOrWhiteSpace(voice.Name)));
    }

    [Fact]
    public async Task InstalledVoiceCanSynthesizeLocalWav()
    {
        var service = new LocalSpeechService();
        var voice = service.GetInstalledVoices().FirstOrDefault();
        if (voice is null) return;

        var destination = Path.Combine(Path.GetTempPath(), $"triangulum-test-{Guid.NewGuid():N}.wav");
        try
        {
            await service.SynthesizeToFileAsync("Offline speech test.", voice.Name,
                AudioOutputFormat.Wav, destination, null, CancellationToken.None);
            Assert.True(File.Exists(destination));
            Assert.True(new FileInfo(destination).Length > 44);
            using var stream = File.OpenRead(destination);
            var header = new byte[4];
            Assert.Equal(4, stream.Read(header, 0, header.Length));
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(header));
        }
        finally
        {
            if (File.Exists(destination)) File.Delete(destination);
        }
    }

    [Fact]
    public async Task InstalledVoiceCanSynthesizeLocalMp3()
    {
        var service = new LocalSpeechService();
        var voice = service.GetInstalledVoices().FirstOrDefault();
        if (voice is null) return;

        var destination = Path.Combine(Path.GetTempPath(), $"triangulum-test-{Guid.NewGuid():N}.mp3");
        try
        {
            await service.SynthesizeToFileAsync("Offline MP3 speech test.", voice.Name,
                AudioOutputFormat.Mp3, destination, null, CancellationToken.None);
            Assert.True(File.Exists(destination));
            Assert.True(new FileInfo(destination).Length > 128);
        }
        finally
        {
            if (File.Exists(destination)) File.Delete(destination);
        }
    }

    [Fact]
    public async Task SynthesizeToFile_SupportsLongMultiChunkTextWithRateAndVolume()
    {
        var service = new LocalSpeechService();
        var voice = service.GetInstalledVoices().FirstOrDefault();
        if (voice is null) return;

        var longText = string.Join("\n\n", Enumerable.Range(1, 90)
            .Select(i => $"Paragraph {i}: offline synthesis chunks assemble seamlessly into one file."));
        var destination = Path.Combine(Path.GetTempPath(), $"triangulum-long-{Guid.NewGuid():N}.mp3");
        try
        {
            await service.SynthesizeToFileAsync(
                longText, voice.Name, AudioOutputFormat.Mp3, destination,
                rate: 2, volume: 90, progress: null, CancellationToken.None);
            Assert.True(File.Exists(destination));
            Assert.True(new FileInfo(destination).Length > 1024);
        }
        finally
        {
            if (File.Exists(destination)) File.Delete(destination);
        }
    }
}
