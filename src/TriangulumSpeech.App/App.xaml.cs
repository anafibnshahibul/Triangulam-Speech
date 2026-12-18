using System.IO;
using System.Windows;
using TriangulumSpeech.Services;

namespace TriangulumSpeech;

public partial class App : Application
{
    public static AppLog Log { get; } = new();
    private SingleInstanceBridge? _singleInstance;
    private MainWindow? _mainWindow;

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        // Touch Log immediately so startup and any early issues are always recorded.
        Log.Info($"Startup args count={e.Args.Length}");

        var initialPath = NormalizeArgumentPath(e.Args.FirstOrDefault());

        _singleInstance = new SingleInstanceBridge();
        if (!_singleInstance.IsPrimaryInstance && _singleInstance.TryForwardToPrimary(initialPath))
        {
            Log.Info("Forwarded launch argument to existing instance.");
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Unhandled UI exception", args.Exception);
            MessageBox.Show("An unexpected error occurred. Details were saved to the application log.",
                "Triangulum Speech", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled process exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        _mainWindow = new MainWindow(initialPath);
        _singleInstance.FileReceived += (_, receivedPath) =>
        {
            Dispatcher.InvokeAsync(() => _mainWindow?.LoadExternalFile(receivedPath));
        };
        _singleInstance.StartListening();
        _mainWindow.Show();
    }

    private static string? NormalizeArgumentPath(string? arg)
    {
        if (string.IsNullOrWhiteSpace(arg)) return null;
        var trimmed = arg.Trim().Trim('"');
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && uri.IsFile)
            return uri.LocalPath;
        return trimmed;
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        Log.Dispose();
    }
}
