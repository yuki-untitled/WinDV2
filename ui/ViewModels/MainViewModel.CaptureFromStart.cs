using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDV.Interop;

namespace WinDV.ViewModels;

// Spec: docs/spec/capture-from-start.md
public sealed partial class MainViewModel
{
    private static readonly TimeSpan CuePollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan DeckStopTimeout = TimeSpan.FromSeconds(10);
    // A deck already at the start of the tape may never report that it is winding.
    private static readonly TimeSpan RewindStartTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RewindTimeout = TimeSpan.FromMinutes(10);

    private CancellationTokenSource? _cue;

    /// <summary>The tape is being wound back before a capture starts.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(PauseCommand), nameof(StopCommand),
        nameof(FastForwardCommand), nameof(RewindCommand), nameof(RecCommand), nameof(CaptureFromStartCommand))]
    public partial bool IsCueing { get; set; }

    private bool CanCaptureFromStart() =>
        !IsBusy && !IsCueing && IsCaptureTool && CanControlDeck && IsLive && !IsCapturing;

    [RelayCommand(CanExecute = nameof(CanCaptureFromStart))]
    private async Task CaptureFromStartAsync()
    {
        DismissError();
        if (CaptureFile.Trim().Length == 0)
        {
            // Better said now than after the tape has been rewound.
            ShowError("Choose where to save the capture first.");
            return;
        }

        using var cue = new CancellationTokenSource();
        CancellationToken cancel = cue.Token;
        _cue = cue;
        IsCueing = true;
        try
        {
            // While the tape plays, "rewind" would only search back with a picture.
            if (!await CueStepAsync(() => Engine.TransportAsync(DeckCommand.Stop), cancel))
            {
                return;
            }
            if (!await WaitForDeckAsync(DeckMode.Stopped, DeckStopTimeout, cancel))
            {
                await FailCueAsync("The tape didn't stop, so the capture wasn't started.", cancel);
                return;
            }

            if (!await CueStepAsync(() => Engine.TransportAsync(DeckCommand.Rewind), cancel))
            {
                return;
            }
            bool winding = await WaitForDeckAsync(DeckMode.Rewind, RewindStartTimeout, cancel);
            if ((winding || Engine.GetStatus().DeckMode != DeckMode.Stopped) &&
                !await WaitForDeckAsync(DeckMode.Stopped, RewindTimeout, cancel))
            {
                await FailCueAsync("The tape didn't finish rewinding, so the capture wasn't started.", cancel);
                return;
            }

            await CueStepAsync(StartCaptureFromHereAsync, cancel);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user, or the pipeline it belonged to is going away.
        }
        catch (EngineException e)
        {
            ShowError(e.Message);
        }
        finally
        {
            _cue = null;
            IsCueing = false;
            UpdateStatus();
        }
    }

    private async Task StartCaptureFromHereAsync()
    {
        if (Engine.GetStatus().State is EngineState.Idle or EngineState.Finished)
        {
            await BuildCaptureAsync();
        }

        // Plays even with deck control off: the user asked for the whole tape.
        await Engine.TransportAsync(DeckCommand.Play);
        await StartCaptureAsync(0);
    }

    // One pipeline action of the cue; false when it failed (and said so).
    private async Task<bool> CueStepAsync(Func<Task> action, CancellationToken cancel)
    {
        await RunAsync(() =>
        {
            cancel.ThrowIfCancellationRequested();
            return action();
        });
        cancel.ThrowIfCancellationRequested();
        return !HasError;
    }

    private async Task<bool> WaitForDeckAsync(DeckMode mode, TimeSpan timeout, CancellationToken cancel)
    {
        long deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (true)
        {
            await Task.Delay(CuePollInterval, cancel);
            EngineStatus status = Engine.GetStatus();
            if (status.State == EngineState.Idle)
            {
                throw new OperationCanceledException(); // the camcorder is gone
            }
            if (status.DeckMode == mode)
            {
                return true;
            }
            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }
        }
    }

    private async Task FailCueAsync(string message, CancellationToken cancel)
    {
        await CueStepAsync(() => Engine.TransportAsync(DeckCommand.Stop), cancel);
        ShowError(message);
    }

    // Gives up on a cue in progress; true if there was one, so the deck may be winding.
    private bool CancelCue()
    {
        CancellationTokenSource? cue = _cue;
        _cue = null;
        cue?.Cancel();
        return cue is not null;
    }
}
