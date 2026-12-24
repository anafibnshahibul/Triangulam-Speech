using System.IO;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;
using TriangulumSpeech.Services;

namespace TriangulumSpeech;

public partial class App : Application
{
    public static AppLog Log { get; } = new();
    public static bool UseLightTheme { get; private set; } = true;
    private SingleInstanceBridge? _singleInstance;
    private MainWindow? _mainWindow;

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        // Touch Log immediately so startup and any early issues are always recorded.
        Log.Info($"Startup args count={e.Args.Length}");
        ApplySystemTheme();
        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;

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
        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        _singleInstance?.Dispose();
        Log.Dispose();
    }

    private void SystemEvents_UserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.Color or UserPreferenceCategory.General)) return;
        if (!Dispatcher.HasShutdownStarted)
            Dispatcher.BeginInvoke(ApplySystemTheme);
    }

    private static void ApplySystemTheme()
    {
        var useLightTheme = true;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
                useLightTheme = value != 0;
        }
        catch (Exception ex)
        {
            Log.Error("Could not read the Windows app theme setting; using light theme.", ex);
        }

        var palette = useLightTheme
            ? new Dictionary<string, string>
            {
                ["SurfaceBrush"] = "#FFF3F6FC",
                ["CardBrush"] = "#FFFFFFFF",
                ["InputBrush"] = "#FFF8FAFD",
                ["BorderBrushDefault"] = "#FFDDE4EF",
                ["MutedBrush"] = "#FF68768D",
                ["AccentBrush"] = "#FF5559C7",
                ["AccentSoftBrush"] = "#FFEDEEFF",
                ["AccentTextBrush"] = "#FFFFFFFF",
                ["MainTextBrush"] = "#FF1B2638",
                ["DefaultButtonBrush"] = "#FFE9EDF5",
                ["DefaultButtonTextBrush"] = "#FF27344A",
                ["FooterBrush"] = "#FFFFFFFF",
                ["PopupBrush"] = "#FFFFFFFF",
                ["HoverBrush"] = "#FFE8ECF5",
                ["SelectedItemBrush"] = "#FFDEDEFF",
                ["FocusBrush"] = "#FF5559C7",
                ["SuccessBrush"] = "#FF16734A",
                ["WarningBrush"] = "#FF9A5B00"
            }
            : new Dictionary<string, string>
            {
                ["SurfaceBrush"] = "#FF111827",
                ["CardBrush"] = "#FF1B2638",
                ["InputBrush"] = "#FF111A29",
                ["BorderBrushDefault"] = "#FF354259",
                ["MutedBrush"] = "#FF91A0B7",
                ["AccentBrush"] = "#FF8B7CFF",
                ["AccentSoftBrush"] = "#FF292448",
                ["AccentTextBrush"] = "#FF111225",
                ["MainTextBrush"] = "#FFF2F5FB",
                ["DefaultButtonBrush"] = "#FF2E3A50",
                ["DefaultButtonTextBrush"] = "#FFF7F6FF",
                ["FooterBrush"] = "#FF151E2E",
                ["PopupBrush"] = "#FF172133",
                ["HoverBrush"] = "#FF2A364F",
                ["SelectedItemBrush"] = "#FF38306E",
                ["FocusBrush"] = "#FFAAA0FF",
                ["SuccessBrush"] = "#FF6EE7B7",
                ["WarningBrush"] = "#FFFBBF24"
            };

        foreach (var (key, value) in palette)
        {
            var color = (Color)ColorConverter.ConvertFromString(value);
            Current.Resources[key] = new SolidColorBrush(color);
        }

        UseLightTheme = useLightTheme;
        foreach (Window window in Current.Windows)
        {
            if (window is MainWindow mainWindow)
                mainWindow.ApplyTitleBarTheme(useLightTheme);
        }
    }
}
