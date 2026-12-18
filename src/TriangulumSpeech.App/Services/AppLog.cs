using System.IO;
using System.Text;

namespace TriangulumSpeech.Services;

public sealed class AppLog : IDisposable
{
    private readonly object _gate = new();
    private readonly StreamWriter? _writer;
    private bool _disposed;

    public AppLog()
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TriangulumSpeech",
                "Logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"triangulum-{DateTime.Now:yyyyMMdd}.log");
            _writer = new StreamWriter(
                new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
                Encoding.UTF8)
            {
                AutoFlush = true
            };
            Info("Application started");
        }
        catch
        {
            _writer = null;
        }
    }

    public void Info(string message) => Write("INFO", message, null);
    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        lock (_gate)
        {
            if (_disposed || _writer is null) return;
            try
            {
                _writer.WriteLine($"{DateTimeOffset.Now:O} [{level}] {message}");
                if (exception is not null) _writer.WriteLine(exception);
            }
            catch
            {
                // Never crash the app because logging failed.
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _writer?.Dispose();
        }
    }
}
