using System.ComponentModel;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinDV.Interop;
using WinDV.Services;
using WinDV.ViewModels;
using WinDV.Views;
using WinRT.Interop;

namespace WinDV;

public sealed partial class MainWindow : Window, INotifyPropertyChanged
{
    // Smallest useful window, in view pixels (scaled by the monitor's DPI).
    private const int MinWidth = 820;
    private const int MinHeight = 640;

    private readonly SettingsStore _settings;
    private readonly DvEngine _engine;
    private readonly nint _hwnd;
    private int _modalCount;
    private bool _closing;
    private bool _readyToClose;

    public MainWindow()
    {
        _settings = SettingsStore.Load();
        Strings.Use(_settings.Language); // before any XAML reads the text
        InitializeComponent();
        Root.Language = Strings.LanguageTag;

        TrySetWorkingDirectory(_settings.WorkingDirectory);
        ViewModel = new MainViewModel(_settings, DispatcherQueue);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        SystemBackdrop = new MicaBackdrop();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "WinDV.ico"));
        SetMinimumWindowSize();

        _hwnd = WindowNative.GetWindowHandle(this);
        _engine = DvEngine.Create(_hwnd, DispatcherQueue);
        ViewModel.Attach(_engine);
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        ViewModel.CloseRequested += (_, _) => _ = ShutdownAndCloseAsync(saveSettings: true);

        (ViewModel.SelectedTool == Tool.Record ? RecordItem : CaptureItem).IsSelected = true;

        SizeChanged += (_, _) => UpdatePreview();
        AppWindow.Closing += AppWindow_Closing;
        Root.Loaded += Root_Loaded;
    }

    public MainViewModel ViewModel { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsSettingsVisible { get; private set; }
    public bool IsMainViewVisible => !IsSettingsVisible;

    // ------------------------------------------------------------------ Startup / shutdown

    private async void Root_Loaded(object sender, RoutedEventArgs e)
    {
        Root.Loaded -= Root_Loaded;
        RestoreWindowPlacement();
        UpdatePreview();

        string[] args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        ParsedCommandLine? commandLine = DvEngine.ParseCommandLine(args);
        if (commandLine is null)
        {
            await ShowDialogAsync(new ContentDialog
            {
                Title = Strings.CommandLineTitle,
                Content = new TextBlock
                {
                    Text = Strings.Usage + "\n\n    WinDV capture [-exit] [[HH:]MI:]SS[.ss] filename\n\n" +
                           "    WinDV record [-exit] filename [filename ...]",
                    FontFamily = new FontFamily("Cascadia Mono,Consolas"),
                    IsTextSelectionEnabled = true,
                },
                CloseButtonText = Strings.Close,
            });
            await ShutdownAndCloseAsync(saveSettings: false); // as before: a usage error changes nothing
            return;
        }

        bool firstRun = _settings.IsFirstRun;
        await ViewModel.StartAsync(commandLine);
        if (commandLine.Mode != CommandLineMode.Interactive)
        {
            return; // a scripted capture or record: no notices
        }

        _ = ViewModel.CheckForUpdatesAsync();
        if (firstRun)
        {
            await ShowAboutAsync();
        }
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_readyToClose)
        {
            return;
        }

        args.Cancel = true;
        _ = ShutdownAndCloseAsync(saveSettings: true);
    }

    // Every close goes through here: Window.Close() alone doesn't raise
    // AppWindow.Closing, and the engine must be shut down before the window goes.
    private async Task ShutdownAndCloseAsync(bool saveSettings)
    {
        if (_closing)
        {
            return;
        }

        _closing = true;

        if (saveSettings)
        {
            SaveWindowPlacement();
        }

        await ViewModel.ShutdownAsync();
        ViewModel.Detach();
        if (saveSettings)
        {
            _settings.WorkingDirectory = Environment.CurrentDirectory;
            try
            {
                _settings.Save();
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                // Settings are a convenience; never block closing on them.
            }
        }
        _engine.Dispose();

        _readyToClose = true;
        Close();
    }

    private static void TrySetWorkingDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Environment.CurrentDirectory = directory;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        dialog.XamlRoot = Root.XamlRoot;
        dialog.Language = Strings.LanguageTag;
        _modalCount++;
        UpdatePreview();
        try
        {
            return await dialog.ShowAsync();
        }
        finally
        {
            _modalCount--;
            UpdatePreview();
        }
    }

    // ------------------------------------------------------------------ Tool, devices, files

    private void ToolSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        ViewModel.SelectedTool = sender.SelectedItem == RecordItem ? Tool.Record : Tool.Capture;
    }

    private void CaptureDevice_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CaptureDeviceBox.SelectedItem is string device && device != ViewModel.CaptureDevice)
        {
            ViewModel.CaptureDevice = device;
        }
    }

    private void RecordDevice_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecordDeviceBox.SelectedItem is string device && device != ViewModel.RecordDevice)
        {
            ViewModel.RecordDevice = device;
        }
    }

    private void ErrorBar_Closed(InfoBar sender, InfoBarClosedEventArgs args) => ViewModel.DismissError();

    private void UpdateBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            ViewModel.DismissUpdate();
        }
    }

    // ------------------------------------------------------------------ Settings and About

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        SettingsPanel.Load(_settings, ViewModel);
        SetSettingsVisible(true);
    }

    private void SettingsPanel_Closed(object? sender, SettingsClosedEventArgs e)
    {
        if (e.Saved)
        {
            ViewModel.ApplySettings();
        }

        SetSettingsVisible(false);
    }

    private void SetSettingsVisible(bool visible)
    {
        IsSettingsVisible = visible;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSettingsVisible)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsMainViewVisible)));
        UpdatePreview();
    }

    private async void About_Click(object sender, RoutedEventArgs e) => await ShowAboutAsync();

    private Task ShowAboutAsync() => ShowDialogAsync(AboutDialog.Create());
}

internal static partial class Win32
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    public static partial uint GetDpiForWindow(nint hwnd);
}
