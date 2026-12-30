using CommunityToolkit.Mvvm.Input;
using WinDV.Interop;

namespace WinDV.ViewModels;

// Spec: docs/spec/refactoring.md
public sealed partial class MainViewModel
{
    private bool CanUseDeckButtons() => !IsBusy && !IsCueing && (IsRecordTool || CanControlDeck);
    private bool CanStop() => IsCueing || CanUseDeckButtons(); // Stop also gives up on a rewind
    private bool CanWind() => !IsBusy && !IsCueing && IsCaptureTool && CanControlDeck;
    private bool CanRec() => !IsBusy && !IsCueing && IsCaptureTool && IsLive;

    [RelayCommand(CanExecute = nameof(CanUseDeckButtons))]
    private Task PlayAsync() => RunAsync(async () =>
    {
        if (IsCaptureTool)
        {
            await Engine.TransportAsync(DeckCommand.Play);
            return;
        }
        switch (_status.State)
        {
            case EngineState.RecordPaused:
                await Engine.RecordStartAsync();
                break;
            case EngineState.Recording:
                break;
            default: // idle or finished: start over with the current file list
                await BuildRecordAsync();
                await Engine.RecordStartAsync();
                break;
        }
    });

    [RelayCommand(CanExecute = nameof(CanUseDeckButtons))]
    private Task PauseAsync() => RunAsync(async () =>
    {
        if (IsCaptureTool)
        {
            await Engine.TransportAsync(DeckCommand.Pause);
            return;
        }
        switch (_status.State)
        {
            case EngineState.Recording:
                await Engine.RecordStopAsync();
                break;
            case EngineState.RecordPaused:
                await Engine.RecordStartAsync();
                break;
            default: // cue up the first frame without recording
                await BuildRecordAsync();
                break;
        }
    });

    [RelayCommand(CanExecute = nameof(CanStop))]
    private Task StopAsync()
    {
        CancelCue(); // first, so a rewind in progress doesn't carry on into a capture
        return StopPipelineAsync();
    }

    private Task StopPipelineAsync() => RunAsync(async () =>
    {
        if (IsCaptureTool)
        {
            if (_status.State == EngineState.Capturing)
            {
                await Engine.CaptureStopAsync();
            }

            await Engine.TransportAsync(DeckCommand.Stop);
            return;
        }
        await InitPipelineAsync();
    });

    [RelayCommand(CanExecute = nameof(CanWind))]
    private Task FastForwardAsync() => RunAsync(() => Engine.TransportAsync(DeckCommand.FastForward));

    [RelayCommand(CanExecute = nameof(CanWind))]
    private Task RewindAsync() => RunAsync(() => Engine.TransportAsync(DeckCommand.Rewind));

    [RelayCommand(CanExecute = nameof(CanRec))]
    private Task RecAsync() => RunAsync(async () =>
    {
        if (_status.State == EngineState.Capturing)
        {
            await Engine.CaptureStopAsync();
            return;
        }
        if (_status.State is EngineState.Idle or EngineState.Finished)
        {
            await BuildCaptureAsync();
        }

        await StartCaptureAsync(0);
    });
}
