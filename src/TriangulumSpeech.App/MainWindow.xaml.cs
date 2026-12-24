using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using TriangulumSpeech.Services;

namespace TriangulumSpeech;

public partial class MainWindow : Window
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;

    private readonly PythonTextExtractor _extractor = new();
    private readonly LocalSpeechService _speechService = new();
    private readonly OnlineSpeechService _onlineSpeechService = new();
    private readonly AudioPreview _preview = new();
    private readonly AppSettings _settings;
    private readonly bool _isInitializing;
    private IReadOnlyList<LocalVoice> _localVoices = Array.Empty<LocalVoice>();
    private IReadOnlyList<OnlineVoice> _onlineVoices = Array.Empty<OnlineVoice>();
    private string _activeEngine = "Sapi";
    private bool _suppressVoiceSelection;

    private CancellationTokenSource? _workCancellation;
    private string? _lastOutputPath;
    private string? _extractedFromFile;
    private string? _extractedWithOcrLang;
    private bool _textEditedManually;
    private bool _suppressTextChanged;

    public MainWindow(string? inputPath)
    {
        _isInitializing = true;
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyTitleBarTheme(App.UseLightTheme);

        _settings = AppSettings.Load();
        OutputFolderBox.Text = _settings.OutputFolder;
        SameFolderCheckBox.IsChecked = _settings.SaveNextToSource;

        OcrLanguageBox.ItemsSource = LocalSpeechService.OcrLanguages;
        OcrLanguageBox.DisplayMemberPath = nameof(OcrLanguage.DisplayName);
        OcrLanguageBox.SelectedValuePath = nameof(OcrLanguage.Code);
        var savedOcr = LocalSpeechService.OcrLanguages.FirstOrDefault(l =>
            string.Equals(l.Code, _settings.OcrLanguage, StringComparison.OrdinalIgnoreCase));
        OcrLanguageBox.SelectedItem = savedOcr ?? LocalSpeechService.OcrLanguages[0];

        FormatBox.SelectedIndex = _settings.Format == AudioOutputFormat.Wav ? 1 : 0;
        SpeechEngineBox.SelectedValue = "Sapi";
        RateSlider.Value = _settings.SpeechRate;
        VolumeSlider.Value = _settings.SpeechVolume;
        UpdateSliderLabels();
        UpdateVoiceHint();
        OpenFolderButton.IsEnabled = Directory.Exists(OutputFolderBox.Text);

        _preview.PlaybackEnded += (_, _) =>
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.InvokeAsync(() => PreviewButton.Content = "▶  Preview");
        };
        _preview.PlaybackFailed += (_, message) =>
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.InvokeAsync(() =>
                {
                    PreviewButton.Content = "▶  Preview";
                    SetStatus($"Preview error: {message}", isWarning: true);
                });
        };

        _isInitializing = false;
        Loaded += (_, _) =>
        {
            _ = InitializeSpeechEnginesAsync();
            if (!string.IsNullOrWhiteSpace(inputPath))
            {
                LoadExternalFile(inputPath);
            }
        };
    }

    private async Task InitializeSpeechEnginesAsync()
    {
        try
        {
            _localVoices = await Task.Run(() => _speechService.GetInstalledVoices());
            if (_localVoices.Count == 0)
            {
                SetStatus("No Windows speech voices are installed.", isWarning: true);
            }
        }
        catch (Exception ex)
        {
            App.Log.Error("Could not load installed speech voices", ex);
            SetStatus("Windows Speech is unavailable on this device.", isWarning: true);
        }

        RefreshVoiceChoices("Sapi");
        await CheckOnlineVoicesAsync(restoreSavedEngine: true);
        UpdateVoiceHint();
    }

    private async Task CheckOnlineVoicesAsync(bool restoreSavedEngine = false)
    {
        EngineStatusText.Text = "Checking online voice availability…";
        RetryOnlineButton.IsEnabled = false;
        InstallOnlineButton.IsEnabled = false;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var voices = await _onlineSpeechService.GetVoicesAsync(timeout.Token);
            if (voices.Count == 0)
                throw new InvalidOperationException("No online voices were returned.");

            _onlineVoices = voices;
            OnlineEngineItem.IsEnabled = true;
            EngineStatusText.Text = $"{voices.Count:N0} online neural voices available.";
            EngineStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            RetryOnlineButton.Visibility = Visibility.Collapsed;
            InstallOnlineButton.Visibility = Visibility.Collapsed;

            if (restoreSavedEngine &&
                string.Equals(_settings.SpeechEngine, "Edge", StringComparison.OrdinalIgnoreCase))
            {
                SetActiveEngine("Edge");
            }
        }
        catch (OperationCanceledException)
        {
            SetOnlineUnavailable("Edge voice discovery timed out. Check your connection and try again.");
        }
        catch (Exception ex)
        {
            App.Log.Info($"Online neural voices unavailable: {ex.Message}");
            var missingPackage = ex.Message.Contains("No module named 'edge_tts'", StringComparison.OrdinalIgnoreCase);
            var missingPython = ex.Message.Contains("Python", StringComparison.OrdinalIgnoreCase) &&
                                (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
                                 ex.Message.Contains("unavailable", StringComparison.OrdinalIgnoreCase));
            SetOnlineUnavailable(missingPackage
                ? "Edge TTS is not installed yet. Install it to enable online neural voices."
                : missingPython
                    ? "Python is not configured. Set up the local Python backend before using Edge TTS."
                    : "Could not reach Edge voice service. Check your connection; Windows SAPI remains available.",
                requiresSetup: missingPackage);
            if (string.Equals(_activeEngine, "Edge", StringComparison.OrdinalIgnoreCase))
            {
                SetActiveEngine("Sapi");
                _settings.SpeechEngine = "Sapi";
                _settings.Save();
            }
        }
        finally
        {
            RetryOnlineButton.IsEnabled = true;
            InstallOnlineButton.IsEnabled = true;
        }
    }

    private void SetOnlineUnavailable(string message, bool requiresSetup = false)
    {
        _onlineVoices = Array.Empty<OnlineVoice>();
        OnlineEngineItem.IsEnabled = false;
        EngineStatusText.Text = message;
        EngineStatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        RetryOnlineButton.Visibility = Visibility.Visible;
        InstallOnlineButton.Visibility = requiresSetup ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RetryOnline_Click(object sender, RoutedEventArgs e)
    {
        _ = CheckOnlineVoicesAsync();
    }

    private async void InstallOnline_Click(object sender, RoutedEventArgs e)
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "backend", "Setup-OnlineSpeech.ps1");
        if (!File.Exists(scriptPath))
        {
            ShowError("The Edge TTS setup component is missing. Repair or reinstall Triangulum Speech.");
            return;
        }

        string basePython;
        try
        {
            basePython = PythonTextExtractor.ResolvePythonPathForVenvSetup();
        }
        catch (Exception ex)
        {
            App.Log.Error("Could not find Python for Edge TTS setup", ex);
            ShowError("Python is required to install Edge TTS. Set up the local Python backend first, then try again.");
            return;
        }

        var targetPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TriangulumSpeech", "online-venv");
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in new[]
        {
            "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
            "-File", scriptPath, "-BasePythonExe", basePython, "-TargetPath", targetPath
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

        InstallOnlineButton.IsEnabled = false;
        RetryOnlineButton.IsEnabled = false;
        ProgressBar.IsIndeterminate = true;
        EngineStatusText.Text = "Installing Edge TTS for this Windows user…";
        EngineStatusText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        SetStatus("Installing online voice support. Local SAPI remains available.");

        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
                throw new InvalidOperationException("Could not start the Edge TTS setup process.");

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var output = await outputTask;
            var error = await errorTask;

            if (process.ExitCode != 0)
            {
                var details = string.Join(Environment.NewLine, new[] { error.Trim(), output.Trim() }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(details)
                    ? "Edge TTS setup failed. Check your internet connection and Python installation."
                    : details);
            }

            App.Log.Info("Per-user Edge TTS setup completed.");
            SetStatus("Edge TTS installed. Checking online voices…", isSuccess: true);
            await CheckOnlineVoicesAsync(restoreSavedEngine: true);
        }
        catch (Exception ex)
        {
            App.Log.Error("Edge TTS setup failed", ex);
            EngineStatusText.Text = "Edge TTS setup failed. Check internet access and try again.";
            EngineStatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            InstallOnlineButton.Visibility = Visibility.Visible;
            RetryOnlineButton.Visibility = Visibility.Visible;
            ShowError(ex.Message);
        }
        finally
        {
            ProgressBar.IsIndeterminate = false;
            InstallOnlineButton.IsEnabled = true;
            RetryOnlineButton.IsEnabled = true;
        }
    }

    private void SpeechEngine_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var selectedEngine = (SpeechEngineBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Sapi";
        if (string.Equals(selectedEngine, _activeEngine, StringComparison.OrdinalIgnoreCase)) return;

        SaveCurrentVoice(_activeEngine);
        SetActiveEngine(selectedEngine);
        SaveSettings();
    }

    private void SetActiveEngine(string engine)
    {
        _activeEngine = string.Equals(engine, "Edge", StringComparison.OrdinalIgnoreCase) ? "Edge" : "Sapi";
        SpeechEngineBox.SelectionChanged -= SpeechEngine_SelectionChanged;
        SpeechEngineBox.SelectedValue = _activeEngine;
        SpeechEngineBox.SelectionChanged += SpeechEngine_SelectionChanged;
        RefreshVoiceChoices(_activeEngine);
        OnlinePrivacyPanel.Visibility = _activeEngine == "Edge" ? Visibility.Visible : Visibility.Collapsed;
        UpdateVoiceHint();
    }

    private void RefreshVoiceChoices(string engine)
    {
        _suppressVoiceSelection = true;
        try
        {
            if (string.Equals(engine, "Edge", StringComparison.OrdinalIgnoreCase))
            {
                VoiceLabel.Text = "ONLINE NEURAL VOICE";
                VoiceBox.ItemsSource = _onlineVoices;
                VoiceBox.DisplayMemberPath = nameof(OnlineVoice.DisplayName);
                VoiceBox.SelectedValuePath = nameof(OnlineVoice.ShortName);
                VoiceBox.SelectedItem = _onlineVoices.FirstOrDefault(v =>
                    string.Equals(v.ShortName, _settings.EdgeVoiceName, StringComparison.OrdinalIgnoreCase))
                    ?? _onlineVoices.FirstOrDefault();
            }
            else
            {
                VoiceLabel.Text = "INSTALLED WINDOWS VOICE";
                VoiceBox.ItemsSource = _localVoices;
                VoiceBox.DisplayMemberPath = nameof(LocalVoice.DisplayName);
                VoiceBox.SelectedValuePath = nameof(LocalVoice.Name);
                VoiceBox.SelectedItem = _localVoices.FirstOrDefault(v =>
                    string.Equals(v.Name, _settings.VoiceName, StringComparison.OrdinalIgnoreCase))
                    ?? _localVoices.FirstOrDefault();
            }
        }
        finally
        {
            _suppressVoiceSelection = false;
        }
    }

    private void Voice_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressVoiceSelection) return;
        SaveSettings();
        UpdateVoiceHint();
    }

    private void SaveCurrentVoice(string engine)
    {
        if (string.Equals(engine, "Edge", StringComparison.OrdinalIgnoreCase))
            _settings.EdgeVoiceName = (VoiceBox.SelectedItem as OnlineVoice)?.ShortName ?? _settings.EdgeVoiceName;
        else
            _settings.VoiceName = (VoiceBox.SelectedItem as LocalVoice)?.Name ?? _settings.VoiceName;
    }

    private void RevokeConsent_Click(object sender, RoutedEventArgs e)
    {
        if (!_settings.EdgeTextConsent) return;
        var result = MessageBox.Show(
            this,
            "Forget your saved permission to send text to the online speech service? You will be asked again before the next online conversion.",
            "Forget online speech consent",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        _settings.EdgeTextConsent = false;
        _settings.Save();
        SetStatus("Online speech consent forgotten.", isSuccess: true);
    }

    public void LoadExternalFile(string? path)
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();

        if (!string.IsNullOrWhiteSpace(path))
        {
            SetSource(path, autoExtract: true);
        }
    }

    private void ChooseFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a file to convert",
            Filter = "Supported documents & images|*.txt;*.md;*.log;*.csv;*.pdf;*.docx;*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.tif;*.tiff|Documents|*.txt;*.md;*.log;*.csv;*.pdf;*.docx|Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.tif;*.tiff|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
            SetSource(dialog.FileName, autoExtract: true);
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Choose where to save the audio", Multiselect = false };
        if (Directory.Exists(OutputFolderBox.Text)) dialog.InitialDirectory = OutputFolderBox.Text;
        if (dialog.ShowDialog(this) == true)
        {
            SameFolderCheckBox.IsChecked = false;
            OutputFolderBox.Text = dialog.FolderName;
            SaveSettings();
        }
    }

    private void SetSource(string path, bool autoExtract)
    {
        try
        {
            path = Path.GetFullPath(path.Trim().Trim('"'));
            if (!File.Exists(path))
            {
                SetStatus("The selected file could not be found.", isWarning: true);
                return;
            }
            if (!PythonTextExtractor.IsSupportedFile(path))
                throw new NotSupportedException("Choose a TXT, MD, LOG, CSV, PDF, DOCX, JPG, PNG, BMP, WEBP, or TIFF file.");

            _preview.Stop();
            PreviewButton.Content = "▶  Preview";
            SourcePathBox.Text = path;
            FileNameBox.Text = Path.GetFileNameWithoutExtension(path);

            if (SameFolderCheckBox.IsChecked == true)
            {
                var sourceDir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(sourceDir) && Directory.Exists(sourceDir))
                    OutputFolderBox.Text = sourceDir;
            }

            _lastOutputPath = null;
            _extractedFromFile = null;
            _extractedWithOcrLang = null;
            _textEditedManually = false;
            PreviewButton.IsEnabled = false;
            OpenFolderButton.IsEnabled = false;
            ExtractButton.IsEnabled = true;

            SetStatus($"Loaded · {FormatFileSize(new FileInfo(path).Length)}");
            if (autoExtract)
            {
                _ = ExtractCurrentSourceAsync();
            }
        }
        catch (Exception ex)
        {
            App.Log.Error("Could not set source file", ex);
            ShowError(ex.Message);
        }
    }

    private async Task<bool> ExtractCurrentSourceAsync()
    {
        var sourcePath = SourcePathBox.Text;
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            ShowError("Choose an existing source file first.");
            return false;
        }

        _workCancellation?.Cancel();
        _workCancellation?.Dispose();
        _workCancellation = new CancellationTokenSource();
        var ct = _workCancellation.Token;

        SetBusy(true);
        ProgressBar.IsIndeterminate = true;
        SetStatus("Extracting text locally…");
        App.Log.Info($"Text extraction started: {sourcePath}");

        try
        {
            var ocrLanguage = (OcrLanguageBox.SelectedItem as OcrLanguage)?.Code ?? "eng";
            var text = await _extractor.ExtractAsync(sourcePath, ocrLanguage, ct);
            ct.ThrowIfCancellationRequested();

            _suppressTextChanged = true;
            ExtractedTextBox.Text = text;
            _suppressTextChanged = false;

            _extractedFromFile = sourcePath;
            _extractedWithOcrLang = ocrLanguage;
            _textEditedManually = false;

            UpdateTextMetrics();
            SetStatus($"Extracted {text.Length:N0} characters · ready to create audio.", isSuccess: true);
            App.Log.Info($"Text extracted ({text.Length} characters)");
            return true;
        }
        catch (OperationCanceledException)
        {
            SetStatus("Extraction canceled.");
            App.Log.Info("Extraction canceled by user");
            return false;
        }
        catch (Exception ex)
        {
            SetStatus("Text extraction failed.", isWarning: true);
            App.Log.Error("Text extraction failed", ex);
            ShowError(ex.Message);
            return false;
        }
        finally
        {
            ProgressBar.IsIndeterminate = false;
            ProgressBar.Value = 0;
            _workCancellation?.Dispose();
            _workCancellation = null;
            SetBusy(false);
        }
    }

    private async void ExtractText_Click(object sender, RoutedEventArgs e)
    {
        await ExtractCurrentSourceAsync();
    }

    private async void Convert_Click(object sender, RoutedEventArgs e)
    {
        var rawFileName = SanitizeAudioBaseName(FileNameBox.Text);
        if (string.IsNullOrWhiteSpace(rawFileName) ||
            rawFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            IsReservedDeviceName(rawFileName))
        {
            ShowError("Enter a valid audio file name.");
            return;
        }

        var outputDir = OutputFolderBox.Text.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(outputDir) || !Directory.Exists(outputDir))
        {
            ShowError("Choose an existing folder for the audio output.");
            return;
        }

        var sourcePath = SourcePathBox.Text;
        var currentOcrLang = (OcrLanguageBox.SelectedItem as OcrLanguage)?.Code ?? "eng";
        var needsExtraction =
            !string.IsNullOrWhiteSpace(sourcePath) &&
            !_textEditedManually &&
            (string.IsNullOrWhiteSpace(ExtractedTextBox.Text) ||
             !string.Equals(_extractedFromFile, sourcePath, StringComparison.OrdinalIgnoreCase) ||
             !string.Equals(_extractedWithOcrLang, currentOcrLang, StringComparison.OrdinalIgnoreCase));

        if (needsExtraction)
        {
            var extracted = await ExtractCurrentSourceAsync();
            if (!extracted) return;
        }

        var textToSpeak = ExtractedTextBox.Text;
        if (string.IsNullOrWhiteSpace(textToSpeak))
        {
            ShowError("Choose a source file or enter text in the Extracted Text box first.");
            return;
        }

        var formatItem = FormatBox.SelectedItem as ComboBoxItem;
        var format = Enum.Parse<AudioOutputFormat>(formatItem?.Tag?.ToString() ?? "Mp3");
        var destination = Path.Combine(outputDir, rawFileName + "." + format.ToString().ToLowerInvariant());

        if (_activeEngine == "Edge" && !_settings.EdgeTextConsent)
        {
            var consent = MessageBox.Show(
                this,
                "To create audio with an online neural voice, the editor text and selected voice/settings will be sent through the community edge-tts client to Microsoft's online speech service. Network metadata may also be visible to the service. File extraction remains on this device. This is not an official Microsoft developer API. Continue and remember this choice?",
                "Allow online speech",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (consent != MessageBoxResult.Yes) return;
            _settings.EdgeTextConsent = true;
            _settings.Save();
        }

        _preview.Stop();
        PreviewButton.Content = "▶  Preview";

        if (File.Exists(destination) &&
            MessageBox.Show(this, $"\"{Path.GetFileName(destination)}\" already exists. Replace it?",
                "Confirm overwrite", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        SaveSettings();

        _workCancellation?.Dispose();
        _workCancellation = new CancellationTokenSource();
        var ct = _workCancellation.Token;

        SetBusy(true);
        ProgressBar.IsIndeterminate = false;
        ProgressBar.Value = 0;
        SetStatus($"{(_activeEngine == "Edge" ? "Creating online neural speech" : "Creating local speech")} · {textToSpeak.Length:N0} characters…");
        App.Log.Info($"Speech synthesis started: {destination}");

        try
        {
            var voiceName = _activeEngine == "Edge"
                ? (VoiceBox.SelectedItem as OnlineVoice)?.ShortName ?? string.Empty
                : (VoiceBox.SelectedItem as LocalVoice)?.Name ?? string.Empty;
            var rate = (int)Math.Round(RateSlider.Value);
            var volume = (int)Math.Round(VolumeSlider.Value);
            var progress = new Progress<double>(value => ProgressBar.Value = value * 100d);

            if (_activeEngine == "Edge")
            {
                await _onlineSpeechService.SynthesizeToFileAsync(
                    textToSpeak, voiceName, format, destination, rate, volume, progress, ct);
            }
            else
            {
                await _speechService.SynthesizeToFileAsync(
                    textToSpeak, voiceName, format, destination, rate, volume, progress, ct);
            }

            _lastOutputPath = destination;
            PreviewButton.IsEnabled = true;
            OpenFolderButton.IsEnabled = true;
            ProgressBar.Value = 100;
            SetStatus($"Saved · {Path.GetFileName(destination)}", isSuccess: true);
            App.Log.Info($"Conversion completed: {destination}");
        }
        catch (OperationCanceledException)
        {
            ProgressBar.Value = 0;
            SetStatus("Conversion canceled.");
            App.Log.Info("Conversion canceled by user");
        }
        catch (Exception ex)
        {
            ProgressBar.Value = 0;
            SetStatus("Conversion failed. See error details.", isWarning: true);
            App.Log.Error("Conversion failed", ex);
            ShowError(ex.Message);
        }
        finally
        {
            _workCancellation?.Dispose();
            _workCancellation = null;
            SetBusy(false);
        }
    }

    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_preview.IsPlaying)
            {
                _preview.Stop();
                PreviewButton.Content = "▶  Preview";
                SetStatus("Preview stopped.");
                return;
            }

            if (_lastOutputPath is null || !File.Exists(_lastOutputPath))
            {
                ShowError("Create an audio file before previewing it.");
                return;
            }

            _preview.Play(_lastOutputPath);
            PreviewButton.Content = "■  Stop";
            SetStatus($"Playing · {Path.GetFileName(_lastOutputPath)}");
        }
        catch (Exception ex)
        {
            App.Log.Error("Audio preview failed", ex);
            PreviewButton.Content = "▶  Preview";
            ShowError("Could not play the audio file. " + ex.Message);
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_lastOutputPath) && File.Exists(_lastOutputPath))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastOutputPath}\"") { UseShellExecute = true });
            }
            else if (Directory.Exists(OutputFolderBox.Text))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{OutputFolderBox.Text}\"") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            App.Log.Error("Could not open output folder", ex);
            ShowError(ex.Message);
        }
    }

    private void CopyText_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ExtractedTextBox.Text)) return;
        Clipboard.SetText(ExtractedTextBox.Text);
        SetStatus("Extracted text copied to clipboard.", isSuccess: true);
    }

    private void SaveText_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ExtractedTextBox.Text)) return;
        var baseName = SanitizeAudioBaseName(FileNameBox.Text);
        var dialog = new SaveFileDialog
        {
            Title = "Save extracted text",
            Filter = "Text file|*.txt|All files|*.*",
            FileName = string.IsNullOrWhiteSpace(baseName) ? "extracted-text.txt" : $"{baseName}.txt",
            InitialDirectory = Directory.Exists(OutputFolderBox.Text) ? OutputFolderBox.Text : string.Empty
        };
        if (dialog.ShowDialog(this) == true)
        {
            File.WriteAllText(dialog.FileName, ExtractedTextBox.Text, System.Text.Encoding.UTF8);
            SetStatus($"Saved text · {Path.GetFileName(dialog.FileName)}", isSuccess: true);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _workCancellation?.Cancel();

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            SetSource(files[0], autoExtract: true);
    }

    private void ExtractedTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_suppressTextChanged)
        {
            _textEditedManually = true;
        }
        UpdateTextMetrics();
    }

    private void SameFolderCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        if (SameFolderCheckBox.IsChecked == true && !string.IsNullOrWhiteSpace(SourcePathBox.Text))
        {
            var dir = Path.GetDirectoryName(SourcePathBox.Text);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                OutputFolderBox.Text = dir;
        }
        SaveSettings();
    }

    private void SettingsControl_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        SaveSettings();
    }

    private void OcrLanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        UpdateVoiceHint();
        SaveSettings();
        if (!string.IsNullOrWhiteSpace(SourcePathBox.Text) && !_textEditedManually)
        {
            SetStatus("OCR language changed. Click Extract text or Create audio to re-extract.");
        }
    }

    private void RateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        UpdateSliderLabels();
        SaveSettings();
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        UpdateSliderLabels();
        SaveSettings();
    }

    private void UpdateSliderLabels()
    {
        if (RateValueText is null || VolumeValueText is null) return;
        var rate = (int)Math.Round(RateSlider.Value);
        RateValueText.Text = rate == 0 ? "Normal (0)" : rate > 0 ? $"Faster (+{rate})" : $"Slower ({rate})";
        VolumeValueText.Text = $"{(int)Math.Round(VolumeSlider.Value)}%";
    }

    private void UpdateVoiceHint()
    {
        if (VoiceHintText is null) return;
        if (_activeEngine == "Edge")
        {
            VoiceHintText.Text = "Neural audio is generated online. Only the text in the editor is sent after you approve it.";
            return;
        }

        var ocr = OcrLanguageBox.SelectedItem as OcrLanguage;
        var voices = VoiceBox.ItemsSource as IReadOnlyList<LocalVoice>;
        if (ocr is not null && voices is not null && voices.Count > 0)
        {
            var matching = LocalSpeechService.FindVoiceForOcrLanguage(voices, ocr.Code);
            if (matching is null)
            {
                VoiceHintText.Text = $"Note: No local Windows SAPI voice is installed for {ocr.DisplayName}; speech will use the selected voice above.";
                return;
            }
        }
        VoiceHintText.Text = "OCR uses local Tesseract .traineddata models; document text stays on this device.";
    }

    private void UpdateTextMetrics()
    {
        var text = ExtractedTextBox.Text ?? string.Empty;
        var hasText = !string.IsNullOrWhiteSpace(text);
        CopyTextButton.IsEnabled = hasText;
        SaveTextButton.IsEnabled = hasText;
        TextMetricsText.Text = hasText
            ? $"{text.Length:N0} chars · {TextChunker.CountWords(text):N0} words"
            : "Ready for text or file";
    }

    private void SaveSettings()
    {
        if (_isInitializing) return;
        if (!string.IsNullOrWhiteSpace(OutputFolderBox.Text) && Directory.Exists(OutputFolderBox.Text))
            _settings.OutputFolder = OutputFolderBox.Text.Trim();
        _settings.SaveNextToSource = SameFolderCheckBox.IsChecked == true;
        var formatItem = FormatBox.SelectedItem as ComboBoxItem;
        _settings.Format = Enum.Parse<AudioOutputFormat>(formatItem?.Tag?.ToString() ?? "Mp3");
        _settings.SpeechEngine = _activeEngine;
        SaveCurrentVoice(_activeEngine);
        _settings.OcrLanguage = (OcrLanguageBox.SelectedItem as OcrLanguage)?.Code ?? "eng";
        _settings.SpeechRate = (int)Math.Round(RateSlider.Value);
        _settings.SpeechVolume = (int)Math.Round(VolumeSlider.Value);
        _settings.Save();
    }

    private void SetBusy(bool busy)
    {
        ConvertButton.IsEnabled = !busy;
        ChooseFileButton.IsEnabled = !busy;
        BrowseFolderButton.IsEnabled = !busy;
        ExtractButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(SourcePathBox.Text);
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        PreviewButton.IsEnabled = !busy && _lastOutputPath is not null && File.Exists(_lastOutputPath);
        OpenFolderButton.IsEnabled = !busy && ((_lastOutputPath is not null && File.Exists(_lastOutputPath)) || Directory.Exists(OutputFolderBox.Text));
        ExtractedTextBox.IsReadOnly = busy;
        FileNameBox.IsEnabled = !busy;
        OutputFolderBox.IsEnabled = !busy;
        SameFolderCheckBox.IsEnabled = !busy;
        SpeechEngineBox.IsEnabled = !busy;
        VoiceBox.IsEnabled = !busy;
        RetryOnlineButton.IsEnabled = !busy;
        InstallOnlineButton.IsEnabled = !busy;
        OcrLanguageBox.IsEnabled = !busy;
        FormatBox.IsEnabled = !busy;
        RateSlider.IsEnabled = !busy;
        VolumeSlider.IsEnabled = !busy;
    }

    private void SetStatus(string message, bool isSuccess = false, bool isWarning = false)
    {
        StatusText.Text = message;
        var resourceKey = isSuccess ? "SuccessBrush" : isWarning ? "WarningBrush" : "MutedBrush";
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, resourceKey);
    }

    public void ApplyTitleBarTheme(bool useLightTheme)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;

        var useDarkMode = useLightTheme ? 0 : 1;
        var result = DwmSetWindowAttribute(
            handle, DwmwaUseImmersiveDarkMode, ref useDarkMode, sizeof(int));
        if (result != 0)
        {
            _ = DwmSetWindowAttribute(
                handle, DwmwaUseImmersiveDarkModeLegacy, ref useDarkMode, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    private static string SanitizeAudioBaseName(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }
        return trimmed.Trim().TrimEnd('.');
    }

    private static bool IsReservedDeviceName(string name)
    {
        var upper = name.ToUpperInvariant();
        return upper is "CON" or "PRN" or "AUX" or "NUL"
            || (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(upper[3]));
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024d:N0} KB";
        return $"{bytes / (1024d * 1024d):N1} MB";
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "Triangulum Speech", MessageBoxButton.OK, MessageBoxImage.Warning);

    protected override void OnClosed(EventArgs e)
    {
        _workCancellation?.Cancel();
        _workCancellation?.Dispose();
        _preview.Dispose();
        base.OnClosed(e);
    }
}
