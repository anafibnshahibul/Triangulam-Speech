using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace TriangulumSpeech.Linux;

public sealed class MainWindow : Window
{
    private readonly TextBox _text = new() { AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MinHeight = 300 };
    private readonly TextBlock _status = new() { Text = "Ready", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly ComboBox _voice = new() { MinWidth = 360, IsEnabled = false };
    private readonly ComboBox _format = new() { ItemsSource = new[] { "MP3", "WAV" }, SelectedIndex = 0, MinWidth = 100 };
    private readonly Button _speak = new() { Content = "Create audio", IsEnabled = false };
    private readonly Button _load = new() { Content = "Open document..." };
    private readonly EdgeSpeechService _speech = new();
    private CancellationTokenSource? _operation;

    public MainWindow()
    {
        Title = "Triangulum Speech";
        Width = 980;
        Height = 720;
        MinWidth = 720;
        MinHeight = 520;

        _load.Click += async (_, _) => await OpenDocumentAsync();
        _speak.Click += async (_, _) => await SynthesizeAsync();

        var loadText = new TextBlock { Text = "Open a TXT, Markdown, CSV, LOG, PDF, DOCX, or image file. Text extraction and OCR run locally." };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        toolbar.Children.Add(_load);
        toolbar.Children.Add(new TextBlock { Text = "Edge voice:", VerticalAlignment = VerticalAlignment.Center });
        toolbar.Children.Add(_voice);
        toolbar.Children.Add(new TextBlock { Text = "Format:", VerticalAlignment = VerticalAlignment.Center });
        toolbar.Children.Add(_format);
        toolbar.Children.Add(_speak);

        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"),
            Margin = new Thickness(18),
            Children =
            {
                new TextBlock { Text = "Triangulum Speech", FontSize = 26, FontWeight = Avalonia.Media.FontWeight.Bold },
                loadText,
                toolbar,
                _text,
                _status
            }
        };
        Grid.SetRow(loadText, 1);
        Grid.SetRow(toolbar, 2);
        Grid.SetRow(_text, 3);
        Grid.SetRow(_status, 4);

        // The status row is added after the editor, so expand the grid to keep the editor usable.
        ((Grid)Content).RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Grid.SetRow(_text, 3);
        Grid.SetRow(_status, 4);
        Opened += async (_, _) => await LoadVoicesAsync();
    }

    private async Task OpenDocumentAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Supported documents") { Patterns = ["*.txt", "*.md", "*.log", "*.csv", "*.pdf", "*.docx", "*.jpg", "*.jpeg", "*.png", "*.bmp", "*.webp", "*.tif", "*.tiff"] }]
        });
        if (files.Count == 0) return;

        await RunOperationAsync("Extracting text...", async token =>
        {
            _text.Text = await PythonBackend.ExtractAsync(files[0].Path.LocalPath, token);
            SetStatus($"Loaded {files[0].Name}. {CountWords(_text.Text):N0} words.");
        });
    }

    private async Task LoadVoicesAsync()
    {
        await RunOperationAsync("Loading Edge voices...", async token =>
        {
            var voices = await _speech.GetVoicesAsync(token);
            _voice.ItemsSource = voices;
            _voice.SelectedIndex = voices.Count > 0 ? 0 : -1;
            _voice.IsEnabled = voices.Count > 0;
            _speak.IsEnabled = voices.Count > 0;
            SetStatus(voices.Count == 0 ? "No Edge voices were returned." : $"Ready. {voices.Count:N0} Edge voices available.");
        });
    }

    private async Task SynthesizeAsync()
    {
        if (_voice.SelectedItem is not OnlineVoice voice || string.IsNullOrWhiteSpace(_text.Text))
        {
            SetStatus("Enter or load text and select an Edge voice.");
            return;
        }

        var files = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "triangulum-speech.mp3",
            FileTypeChoices = [new FilePickerFileType("MP3 audio") { Patterns = ["*.mp3"] }, new FilePickerFileType("WAV audio") { Patterns = ["*.wav"] }]
        });
        if (files is null) return;

        var format = string.Equals(_format.SelectedItem?.ToString(), "WAV", StringComparison.OrdinalIgnoreCase) ? AudioOutputFormat.Wav : AudioOutputFormat.Mp3;
        await RunOperationAsync("Creating audio...", token => _speech.SynthesizeToFileAsync(_text.Text!, voice.ShortName, format, files.Path.LocalPath, token));
        SetStatus($"Saved {files.Name}.");
    }

    private async Task RunOperationAsync(string message, Func<CancellationToken, Task> action)
    {
        _operation?.Cancel();
        _operation = new CancellationTokenSource();
        _load.IsEnabled = false;
        _speak.IsEnabled = false;
        SetStatus(message);
        try { await action(_operation.Token); }
        catch (OperationCanceledException) { SetStatus("Cancelled."); }
        catch (Exception ex) { SetStatus(ex.Message); }
        finally { _load.IsEnabled = true; _speak.IsEnabled = _voice.ItemsView?.Count > 0; }
    }

    private void SetStatus(string message) => Dispatcher.UIThread.Post(() => _status.Text = message);

    private static int CountWords(string? text) => string.IsNullOrWhiteSpace(text) ? 0 : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
