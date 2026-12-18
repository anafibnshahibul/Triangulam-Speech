using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace TriangulumSpeech.Services;

public sealed class SingleInstanceBridge : IDisposable
{
    private readonly Mutex? _mutex;
    private readonly CancellationTokenSource _cts = new();
    private readonly string _pipeName;

    public bool IsPrimaryInstance { get; }
    public event EventHandler<string>? FileReceived;

    public SingleInstanceBridge()
    {
        var userSid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        var safeId = new string(userSid.Where(char.IsLetterOrDigit).ToArray());
        var mutexName = $"Local\\TriangulumSpeech_Mutex_{safeId}";
        _pipeName = $"TriangulumSpeech_Pipe_{safeId}";

        try
        {
            _mutex = new Mutex(initiallyOwned: true, name: mutexName, out var createdNew);
            IsPrimaryInstance = createdNew;
        }
        catch
        {
            IsPrimaryInstance = true;
        }
    }

    public bool TryForwardToPrimary(string? argument)
    {
        if (IsPrimaryInstance) return false;
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            client.Connect(1500);
            var payload = Encoding.UTF8.GetBytes((argument ?? string.Empty).Trim());
            client.Write(payload, 0, payload.Length);
            client.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void StartListening()
    {
        if (!IsPrimaryInstance) return;
        _ = Task.Run(ListenLoopAsync);
    }

    private async Task ListenLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(_cts.Token);
                using var reader = new StreamReader(server, Encoding.UTF8);
                var message = await reader.ReadToEndAsync(_cts.Token);
                FileReceived?.Invoke(this, message.Trim());
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                App.Log.Error("Single-instance pipe listener error", ex);
                await Task.Delay(250);
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        if (IsPrimaryInstance)
        {
            try { _mutex?.ReleaseMutex(); }
            catch (ApplicationException) { }
        }
        _mutex?.Dispose();
    }
}
