using WinDV.Interop;

namespace WinDV.ViewModels;

// Spec: docs/spec/rewind-after-capture.md
public sealed partial class MainViewModel
{
    private bool _rewoundAfterCapture;

    // Only when the capture ended because the tape did.
    private bool ShouldRewindAfter(StopReason reason) =>
        _settings.RewindAfterCapture && IsCaptureTool && CanControlDeck && !IsCueing &&
        reason is StopReason.SignalLost or StopReason.PictureFrozen;

    // Calls the engine directly rather than through RunAsync, which would dismiss
    // the notice saying the capture has finished. Shares the "From start" state,
    // so Stop (and anything else that cancels that) gives up on this too.
    private async Task RewindAfterCaptureAsync()
    {
        using var cue = new CancellationTokenSource();
        CancellationToken cancel = cue.Token;
        _cue = cue;
        IsCueing = true;
        try
        {
            await Engine.TransportAsync(DeckCommand.Stop);
            if (!await WaitForDeckAsync(DeckMode.Stopped, DeckStopTimeout, cancel))
            {
                ShowError(Strings.TapeNotRewound);
                return;
            }

            await Engine.TransportAsync(DeckCommand.Rewind);
            _rewoundAfterCapture = true;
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
}
