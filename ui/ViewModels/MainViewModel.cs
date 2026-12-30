using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using WinDV.Interop;
using WinDV.Services;

namespace WinDV.ViewModels;

public enum Tool
{
    Capture = 0,
    Record = 1,
}

/// <summary>
/// The main window's state and commands. Capture: the transport buttons drive the
/// camcorder and the preview follows the tape; REC writes AVI files. Record to
/// tape: Play records the chosen files onto the tape, Pause holds the current
/// frame, Stop resets.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    private readonly SettingsStore _settings;
    private readonly DispatcherQueue _dispatcher;
    private readonly DispatcherQueueTimer _timer;
    private readonly DispatcherQueueTimer _deviceTimer;
    private readonly SemaphoreSlim _busy = new(1, 1);
    private readonly HashSet<string> _presentDevices = [];
    private DeviceChangeWatcher? _deviceWatcher;
    private bool _waitingForDevice;
    private DvEngine? _engine;
    private EngineStatus _status;
    private bool _exitOnFinish;
    private bool _suppressToolChange;

    public MainViewModel(SettingsStore settings, DispatcherQueue dispatcher)
    {
        _settings = settings;
        // No engine is attached yet, so these don't trigger pipeline rebuilds.
        SelectedTool = (Tool)settings.SelectedTool;
        CaptureDevice = settings.CaptureDevice;
        RecordDevice = settings.RecordDevice;
        CaptureFile = settings.CaptureFile;
        RecordFiles = settings.RecordFile;
        PreviewVolume = settings.PreviewVolume;
        PreviewMuted = settings.PreviewMuted;
        Timecode = FormatTimecode(-1);
        RecordedAt = StatusText = DeckText = DroppedText = ErrorMessage = SignalText = DiskText = FileFrameText = "";
        ErrorTitle = "Something went wrong";
        ErrorSeverity = InfoBarSeverity.Error;
        UpdateTitle = "";
        UpdateUri = new Uri(Views.AboutDialog.ProjectUrl);
        UpdateCheckStatus = "";
        IsInstalledCopy = InstallInfo.IsInstalledCopy();

        _dispatcher = dispatcher;
        _timer = dispatcher.CreateTimer();
        _timer.Interval = PollInterval;
        _timer.Tick += (_, _) => UpdateStatus();
        _deviceTimer = dispatcher.CreateTimer();
        _deviceTimer.Interval = DeviceSettleTime;
        _deviceTimer.IsRepeating = false;
        _deviceTimer.Tick += (_, _) => _ = OnDevicesChangedAsync();
    }

    /// <summary>The window should close (a command-line run has finished).</summary>
    public event EventHandler? CloseRequested;

    public SettingsStore Settings => _settings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCaptureTool), nameof(IsRecordTool))]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(PauseCommand), nameof(StopCommand),
        nameof(FastForwardCommand), nameof(RewindCommand), nameof(RecCommand), nameof(CaptureFromStartCommand))]
    public partial Tool SelectedTool { get; set; }

    [ObservableProperty] public partial string CaptureDevice { get; set; }
    [ObservableProperty] public partial string RecordDevice { get; set; }
    [ObservableProperty] public partial string CaptureFile { get; set; }
    [ObservableProperty] public partial string RecordFiles { get; set; }

    [ObservableProperty] public partial string Timecode { get; set; }
    [ObservableProperty] public partial string RecordedAt { get; set; }
    [ObservableProperty] public partial string StatusText { get; set; }
    [ObservableProperty] public partial string DeckText { get; set; }
    [ObservableProperty] public partial string DroppedText { get; set; }
    [ObservableProperty] public partial double QueueFill { get; set; }
    [ObservableProperty] public partial bool IsQueueVisible { get; set; }
    [ObservableProperty] public partial double FileFrameFill { get; set; }
    [ObservableProperty] public partial string FileFrameText { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CaptureFromStartCommand))]
    public partial bool IsCapturing { get; set; }
    [ObservableProperty] public partial bool IsRecordingToTape { get; set; }
    [ObservableProperty] public partial bool IsPlaying { get; set; }
    [ObservableProperty] public partial bool IsPaused { get; set; }
    /// <summary>Winding or cueing forward: lights up Fast-forward.</summary>
    [ObservableProperty] public partial bool IsGoingForward { get; set; }
    /// <summary>Winding or cueing backward: lights up Rewind.</summary>
    [ObservableProperty] public partial bool IsGoingBackward { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(PauseCommand), nameof(StopCommand),
        nameof(FastForwardCommand), nameof(RewindCommand), nameof(RecCommand), nameof(CaptureFromStartCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(PauseCommand), nameof(StopCommand),
        nameof(FastForwardCommand), nameof(RewindCommand), nameof(RecCommand), nameof(CaptureFromStartCommand))]
    public partial bool CanControlDeck { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecCommand), nameof(CaptureFromStartCommand))]
    public partial bool IsLive { get; set; }

    /// <summary>A pipeline is running, so the preview window has something to show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPlaceholder))]
    public partial bool HasPicture { get; set; }

    public bool ShowsPlaceholder => !HasPicture;

    /// <summary>The live preview's audio volume, 0-100. Applied to the engine immediately.</summary>
    [ObservableProperty] public partial int PreviewVolume { get; set; }
    [ObservableProperty] public partial bool PreviewMuted { get; set; }

    partial void OnPreviewVolumeChanged(int value) => ApplyOptions();
    partial void OnPreviewMutedChanged(bool value) => ApplyOptions();

    [RelayCommand]
    private void ToggleMute() => PreviewMuted = !PreviewMuted;

    /// <summary>"Signal" / "No signal": whether DV frames are arriving from the source.</summary>
    [ObservableProperty] public partial string SignalText { get; set; }
    [ObservableProperty] public partial bool HasSignal { get; set; }

    /// <summary>Free space where captures go, e.g. "412 GB free, about 31 h of DV".</summary>
    [ObservableProperty] public partial string DiskText { get; set; }
    [ObservableProperty] public partial bool IsDiskLow { get; set; }

    [ObservableProperty] public partial string ErrorTitle { get; set; }
    [ObservableProperty] public partial InfoBarSeverity ErrorSeverity { get; set; }
    [ObservableProperty] public partial string ErrorMessage { get; set; }
    [ObservableProperty] public partial bool HasError { get; set; }

    public bool IsCaptureTool => SelectedTool == Tool.Capture;
    public bool IsRecordTool => SelectedTool == Tool.Record;

    public void Attach(DvEngine engine)
    {
        _engine = engine;
        _engine.Error += (_, message) => _ = OnEngineErrorAsync(message);
        _engine.DvTimeChanged += (_, _) => UpdateStatus();
        _deviceWatcher = new DeviceChangeWatcher(_dispatcher);
        _deviceWatcher.Changed += (_, _) => RestartDeviceTimer();
        _timer.Start();
    }

    public void Detach()
    {
        _timer.Stop();
        _deviceTimer.Stop();
        _deviceWatcher?.Dispose();
        _deviceWatcher = null;
        _settings.SelectedTool = (int)SelectedTool;
        _settings.CaptureDevice = CaptureDevice;
        _settings.RecordDevice = RecordDevice;
        _settings.CaptureFile = CaptureFile;
        _settings.RecordFile = RecordFiles;
        _settings.PreviewVolume = PreviewVolume;
        _settings.PreviewMuted = PreviewMuted;
        _engine = null;
    }

    public void DismissError()
    {
        HasError = false;
        ErrorMessage = "";
    }

    // Spec: docs/spec/bugs/17_browse-button.md
    public void ReportBrowseFailure(string reason) => ShowError($"Couldn't choose a capture file: {reason}");

    /// <summary>Settings changed: push the engine options, and rebuild if the pipeline depends on them.</summary>
    public void ApplySettings()
    {
        ApplyOptions();
        if (!_settings.CheckForUpdates)
        {
            HasUpdate = false;
        }
        else if (!HasUpdate)
        {
            _ = CheckForUpdatesAsync();
        }
    }

    // ------------------------------------------------------------------ Tool / device changes

    partial void OnSelectedToolChanged(Tool value)
    {
        _settings.SelectedTool = (int)value;
        if (!_suppressToolChange && _engine is not null)
        {
            _ = RunAsync(InitPipelineAsync, resetOnError: false);
        }
    }

    partial void OnCaptureFileChanged(string value) => _lastDiskCheck = null;

    partial void OnCaptureDeviceChanged(string oldValue, string newValue)
    {
        if (oldValue is not null && oldValue != newValue && IsCaptureTool && _engine is not null && newValue.Length > 0)
        {
            _ = RunAsync(InitPipelineAsync, resetOnError: false);
        }
    }

    private void ShowError(string message) =>
        ShowMessage("Something went wrong", message, InfoBarSeverity.Error);

    private void ShowMessage(string title, string message, InfoBarSeverity severity)
    {
        ErrorTitle = title;
        ErrorMessage = message;
        ErrorSeverity = severity;
        HasError = true;
        UpdateStatus();
    }
}
