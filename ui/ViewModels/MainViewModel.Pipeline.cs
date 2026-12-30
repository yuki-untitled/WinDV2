using WinDV.Interop;
using WinDV.Services;

namespace WinDV.ViewModels;

// Spec: docs/spec/refactoring.md
public sealed partial class MainViewModel
{
    /// <summary>First start: devices, then the pipeline or the command-line job.</summary>
    public async Task StartAsync(ParsedCommandLine? commandLine)
    {
        await RefreshDevicesAsync();
        if (commandLine is null || commandLine.Mode == CommandLineMode.Interactive)
        {
            await RunAsync(InitPipelineAsync, resetOnError: false);
            return;
        }

        _exitOnFinish = commandLine.ExitOnFinish;
        _suppressToolChange = true;
        if (commandLine.Mode == CommandLineMode.Capture)
        {
            SelectedTool = Tool.Capture;
            CaptureFile = commandLine.Files;
            _suppressToolChange = false;
            await RunAsync(async () =>
            {
                await BuildCaptureAsync();
                await StartCaptureAsync(commandLine.Duration);
            });
        }
        else
        {
            SelectedTool = Tool.Record;
            RecordFiles = commandLine.Files;
            _suppressToolChange = false;
            await RunAsync(async () =>
            {
                await BuildRecordAsync();
                await Engine.RecordStartAsync();
            });
        }
    }

    /// <summary>Called when the window closes: leaves the deck stopped if WinDV was driving it.</summary>
    public async Task ShutdownAsync()
    {
        if (_engine is null)
        {
            return;
        }

        bool winding = CancelCue();
        // A rewind started after a capture carries on after WinDV has gone.
        bool leaveRewinding = _rewoundAfterCapture &&
            _engine.GetStatus().DeckMode is DeckMode.Rewind or DeckMode.Stopped;
        try
        {
            if (winding || (!leaveRewinding && IsCaptureTool && CanControlDeck && _settings.DeckControl))
            {
                await _engine.TransportAsync(DeckCommand.Stop);
            }
        }
        catch (EngineException)
        {
            // Closing anyway.
        }
    }

    private DvEngine Engine => _engine ?? throw new EngineException(Strings.EngineNotRunning);

    // "InitVideo": capture shows the live picture straight away; record waits
    // until files are chosen and Play is pressed.
    private async Task InitPipelineAsync()
    {
        _exitOnFinish = false;
        _waitingForDevice = false;
        if (CancelCue())
        {
            // Another tool or device, or an error: don't leave the tape winding.
            await Engine.TransportAsync(DeckCommand.Stop);
        }
        if (IsCaptureTool)
        {
            StatusText = Strings.Connecting;
            try
            {
                await BuildCaptureAsync();
            }
            catch (EngineException e) when (e.DeviceNotFound)
            {
                // Turned off or unplugged: not an error. The device watcher
                // connects as soon as it appears.
                _waitingForDevice = true;
            }
        }
        else
        {
            await Engine.ResetAsync();
        }
        UpdateStatus();
    }

    private async Task BuildCaptureAsync()
    {
        ApplyOptions();
        if (string.IsNullOrWhiteSpace(CaptureDevice))
        {
            throw new EngineException(Strings.ChooseDevice);
        }

        await Engine.BuildCaptureAsync(CaptureDevice);
    }

    private async Task StartCaptureAsync(long duration)
    {
        string fileBase = CapturePath.BaseFor(CaptureFile); // Spec: docs/spec/default-filename.md

        if (_settings.DeckControl && CanControlDeckNow() && !IsTapeMoving())
        {
            await Engine.TransportAsync(DeckCommand.Play);
        }

        await Engine.CaptureStartAsync(fileBase, _settings.DateTimeFormat, _settings.SuffixDigits, duration);
    }

    private async Task BuildRecordAsync()
    {
        ApplyOptions();
        if (string.IsNullOrWhiteSpace(RecordFiles))
        {
            throw new EngineException(Strings.ChooseFiles);
        }

        if (string.IsNullOrWhiteSpace(RecordDevice))
        {
            throw new EngineException(Strings.ChooseDevice);
        }

        string list = $"{_settings.AviPrefix}|{RecordFiles}|{_settings.AviSuffix}";
        await Engine.BuildRecordAsync(list, RecordDevice);
    }

    private bool CanControlDeckNow() => Engine.GetStatus().CanControlDeck;

    private bool IsTapeMoving() => Engine.GetStatus().DeckMode is DeckMode.Playing;

    private void ApplyOptions()
    {
        // On the capture tab the buttons drive the deck directly; "deck control"
        // then only means REC starts the tape (see StartCaptureAsync). Recording
        // to tape needs the engine to put the deck into record itself.
        _engine?.SetOptions(new EngineOptions(
            _settings.Type2Avi,
            _settings.DiscontinuityThreshold,
            _settings.MaxAviFrames,
            _settings.EveryNth,
            _settings.RecordPreview,
            DeckFollowsPipeline: IsRecordTool && _settings.DeckControl,
            _settings.SignalLossSeconds,
            PreviewVolume,
            PreviewMuted,
            _settings.SkipBlankParts,
            _settings.ChapterList,
            _settings.SplitByDay));
    }

    /// <summary>
    /// Runs one pipeline action at a time. On failure the pipeline is reset (as
    /// the original WinDV did) and the first error is shown.
    /// </summary>
    private async Task RunAsync(Func<Task> action, bool resetOnError = true)
    {
        if (_engine is null)
        {
            return;
        }

        await _busy.WaitAsync();
        IsBusy = true;
        try
        {
            DismissError();
            await action();
        }
        catch (EngineException e)
        {
            if (resetOnError)
            {
                try
                {
                    await InitPipelineAsync();
                }
                catch (EngineException)
                {
                    // Report the original problem, not the consequence.
                }
            }
            ShowError(e.Message);
        }
        finally
        {
            IsBusy = false;
            _busy.Release();
            UpdateStatus();
        }
    }

    private async Task OnEngineErrorAsync(string message)
    {
        await RunAsync(InitPipelineAsync, resetOnError: false);
        ShowError(message);
    }
}
