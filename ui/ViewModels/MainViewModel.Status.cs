using WinDV.Interop;
using Microsoft.UI.Xaml.Controls;

namespace WinDV.ViewModels;

// Spec: docs/spec/refactoring.md
public sealed partial class MainViewModel
{
    // A capture or recording just ended by itself: say why, once.
    private void AnnounceStop(StopReason reason)
    {
        switch (reason)
        {
            case StopReason.SignalLost:
                ShowMessage(Strings.CaptureFinished, Strings.NoVideoStopped(_settings.SignalLossSeconds),
                    InfoBarSeverity.Informational);
                break;
            case StopReason.PictureFrozen: // Spec: docs/spec/tape-end-freeze.md
                ShowMessage(Strings.CaptureFinished, _settings.SkipBlankParts
                    ? Strings.BlankTapeStopped
                    : Strings.FrozenStopped(_settings.SignalLossSeconds), InfoBarSeverity.Informational);
                break;
            case StopReason.DiskFull:
                ShowMessage(Strings.DiskFullTitle, Strings.DiskFullMessage, InfoBarSeverity.Warning);
                break;
        }
    }

    private void UpdateStatus()
    {
        if (_engine is null)
        {
            return;
        }

        _status = _engine.GetStatus();
        var s = _status;

        HasPicture = s.State != EngineState.Idle;
        UpdateSignal(s);
        IsLive = s.State is EngineState.CapturePaused or EngineState.Capturing or EngineState.Finished;
        IsCapturing = s.State == EngineState.Capturing;
        IsRecordingToTape = s.State == EngineState.Recording;
        CanControlDeck = s.CanControlDeck;
        IsPlaying = s.DeckMode == DeckMode.Playing || s.State == EngineState.Recording;
        IsPaused = s.DeckMode == DeckMode.Paused || s.State == EngineState.RecordPaused;
        IsGoingForward = s.DeckMode is DeckMode.FastForward or DeckMode.CueForward;
        IsGoingBackward = s.DeckMode is DeckMode.Rewind or DeckMode.CueReverse;

        Timecode = FormatTimecode(s.State == EngineState.Idle ? -1 : s.Time);
        RecordedAt = s.DvTime > 0
            ? DateTimeOffset.FromUnixTimeSeconds(s.DvTime).ToLocalTime().ToString("G")
            : "";
        DeckText = s.State == EngineState.Idle ? "" : DeckModeText(s);
        DroppedText = s.State == EngineState.Capturing && s.Dropped > 0 ? Strings.Dropped(s.Dropped) : "";
        IsQueueVisible = s.State is EngineState.Capturing or EngineState.Recording or EngineState.RecordPaused;
        QueueFill = s.QueueCapacity > 0 ? 100.0 * s.QueueLoad / s.QueueCapacity : 0;
        UpdateFileFrameProgress(s);
        if (!IsBusy || s.State != EngineState.Idle)
        {
            StatusText = StateText(s.State, s.StopReason, s.SkippingBlank);
        }

        UpdateDiskSpace();

        // Update _lastState first: AnnounceStop -> ShowMessage calls back in here.
        bool justFinished = s.State == EngineState.Finished && _lastState != EngineState.Finished;
        _lastState = s.State;
        if (s.State == EngineState.Capturing)
        {
            _rewoundAfterCapture = false;
        }
        if (justFinished)
        {
            // Started before the notice, which comes back in here: an -exit run
            // must see that there is still a rewind to send.
            if (ShouldRewindAfter(s.StopReason))
            {
                _ = RewindAfterCaptureAsync();
            }

            AnnounceStop(s.StopReason);
        }

        if (s.State == EngineState.Finished && _exitOnFinish && !IsCueing)
        {
            _exitOnFinish = false;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    // Frames toward the "max frames per file" limit, and roughly how long is
    // left, estimated from this session's own average frame duration
    // (s.Time is a REFERENCE_TIME in 100 ns units, i.e. exactly a TimeSpan tick).
    private void UpdateFileFrameProgress(EngineStatus s)
    {
        // With a chapter list or one file a day, the frame limit doesn't apply.
        if (s.State != EngineState.Capturing || s.FileFrameCount < 0 || _settings.MaxAviFrames <= 0 ||
            _settings.ChapterList || _settings.SplitByDay)
        {
            FileFrameFill = 0;
            FileFrameText = "";
            return;
        }

        int max = _settings.MaxAviFrames;
        FileFrameFill = 100.0 * Math.Min(s.FileFrameCount, max) / max;
        string text = $"{s.FileFrameCount:N0} / {max:N0}";
        if (s.Counter > 0)
        {
            double ticksPerFrame = (double)s.Time / s.Counter;
            long remainingFrames = Math.Max(0, max - s.FileFrameCount);
            string eta = FormatFileEta(TimeSpan.FromTicks((long)(ticksPerFrame * remainingFrames)));
            text += $" · {Strings.TimeLeft(eta)}";
        }
        FileFrameText = text;
    }

    private static string FormatFileEta(TimeSpan t) =>
        t.TotalHours >= 1
            ? Strings.HoursMinutes((int)t.TotalHours, t.Minutes)
            : Strings.MinutesSeconds(t.Minutes, t.Seconds);

    private int _lastFrames;
    private long _lastFrameTick;

    // A signal is present while the frame count keeps moving; allow a second
    // of silence before saying otherwise, so a status poll between frames
    // doesn't flicker.
    private void UpdateSignal(EngineStatus s)
    {
        long now = Environment.TickCount64;
        if (s.FramesReceived != _lastFrames)
        {
            _lastFrames = s.FramesReceived;
            _lastFrameTick = now;
        }
        bool live = s.State != EngineState.Idle;
        HasSignal = live && s.FramesReceived > 0 && now - _lastFrameTick < 1000;
        SignalText = !live ? "" : HasSignal ? Strings.Signal : Strings.NoSignal;
    }

    private string StateText(EngineState state, StopReason reason, bool skippingBlank) => state switch
    {
        EngineState.CapturePaused or EngineState.Finished when IsCueing => Strings.Rewinding,
        EngineState.CapturePaused => Strings.LivePressRec,
        EngineState.Capturing when skippingBlank => Strings.SkippingBlank,
        EngineState.Capturing => Strings.CapturingToDisk,
        EngineState.RecordPaused => Strings.ReadyToRecord,
        EngineState.Recording => Strings.RecordingToTape,
        EngineState.Finished => reason switch
        {
            StopReason.Duration => Strings.FinishedDuration,
            StopReason.EndOfFiles => Strings.FinishedEndOfFiles,
            StopReason.SignalLost => Strings.FinishedSignalEnded,
            StopReason.DiskFull => Strings.StoppedDiskFull,
            StopReason.PictureFrozen => Strings.FinishedFrozen,
            _ => Strings.Finished,
        },
        _ when !IsCaptureTool => Strings.ChooseFilesToRecord,
        _ when _waitingForDevice => Strings.NotConnectedTurnOn,
        _ => Strings.NotConnected,
    };

    private EngineState _lastState;

    private static string DeckModeText(EngineStatus s)
    {
        if (!s.CanControlDeck)
        {
            return Strings.NoDeckControl;
        }

        return s.DeckMode switch
        {
            DeckMode.Stopped => Strings.DeckStopped,
            DeckMode.Playing => Strings.DeckPlaying,
            DeckMode.Paused => Strings.DeckPaused,
            DeckMode.FastForward => Strings.FastForward,
            DeckMode.Rewind => Strings.Rewind,
            DeckMode.CueForward => Strings.DeckCueForward,
            DeckMode.CueReverse => Strings.DeckCueReverse,
            DeckMode.Recording => Strings.DeckRecording,
            DeckMode.RecordPaused => Strings.DeckRecordPause,
            _ => "",
        };
    }

    /// <summary>h:mm:ss.t from 100 ns units; blank when there is no position.</summary>
    public static string FormatTimecode(long time)
    {
        if (time < 0)
        {
            return "-:--:--.-";
        }

        long tenths = time / 1_000_000;
        return $"{tenths / 36000}:{tenths / 600 % 60:00}:{tenths / 10 % 60:00}.{tenths % 10}";
    }
}
