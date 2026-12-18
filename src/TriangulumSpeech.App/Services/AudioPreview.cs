using System.IO;
using System.Windows.Media;

namespace TriangulumSpeech.Services;

public sealed class AudioPreview : IDisposable
{
    private MediaPlayer? _player;
    private bool _isPlaying;

    public bool IsPlaying => _isPlaying;
    public event EventHandler? PlaybackEnded;
    public event EventHandler<string>? PlaybackFailed;

    private MediaPlayer EnsurePlayer()
    {
        if (_player is not null) return _player;
        _player = new MediaPlayer();
        _player.MediaEnded += (_, _) =>
        {
            Stop();
            PlaybackEnded?.Invoke(this, EventArgs.Empty);
        };
        _player.MediaFailed += (_, args) =>
        {
            Stop();
            PlaybackFailed?.Invoke(this, args.ErrorException?.Message ?? "Media playback failed.");
        };
        return _player;
    }

    public void Play(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new FileNotFoundException("The audio file could not be found.", path);

        Stop();
        var player = EnsurePlayer();
        player.Open(new Uri(Path.GetFullPath(path), UriKind.Absolute));
        player.Play();
        _isPlaying = true;
    }

    public void Stop()
    {
        _isPlaying = false;
        if (_player is null) return;
        try
        {
            _player.Stop();
            _player.Close();
        }
        catch
        {
            // Ignore cleanup errors if MediaPlayer was already closed.
        }
    }

    public void Dispose() => Stop();
}
