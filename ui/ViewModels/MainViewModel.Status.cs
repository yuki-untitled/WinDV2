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
                ShowMessage("Capture finished", $"No video arrived for {_settings.SignalLossSeconds} seconds " +
                    "(end of the tape?), so the capture was stopped and the file saved.", InfoBarSeverity.Informational);
                break;
            case StopReason.PictureFrozen: // Spec: docs/spec/tape-end-freeze.md
                ShowMessage("Capture finished", _settings.SkipBlankParts
                    ? "The tape was blank for 5 minutes (end of the tape?), so the capture was stopped and the file saved."
                    : $"The picture stayed frozen for {_settings.SignalLossSeconds} seconds (end of the tape?), so " +
                      "the capture was stopped and the file saved without the frozen part.",
                    InfoBarSeverity.Informational);
                break;
            case StopReason.DiskFull:
                ShowMessage("Capture stopped: the disk is almost full",
                    "The capture was stopped and the file saved before the disk filled up. Free up some space, " +
                    "or choose another drive, then press REC to continue.", InfoBarSeverity.Warning);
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
        DroppedText = s.State == EngineState.Capturing && s.Dropped > 0 ? $"{s.Dropped} dropped" : "";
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
        if (justFinished)
        {
            AnnounceStop(s.StopReason);
        }

        if (s.State == EngineState.Finished && _exitOnFinish)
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
        // With a chapter list the file isn't split, so there is no limit to approach.
        if (s.State != EngineState.Capturing || s.FileFrameCount < 0 || _settings.MaxAviFrames <= 0 ||
            _settings.ChapterList)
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
            text += $" · ~{FormatFileEta(TimeSpan.FromTicks((long)(ticksPerFrame * remainingFrames)))} left";
        }
        FileFrameText = text;
    }

    private static string FormatFileEta(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}m" : $"{t.Minutes}m {t.Seconds}s";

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
        SignalText = !live ? "" : HasSignal ? "Signal" : "No signal";
    }

    private string StateText(EngineState state, StopReason reason, bool skippingBlank) => state switch
    {
        EngineState.CapturePaused or EngineState.Finished when IsCueing => "Rewinding the tape to the start...",
        EngineState.CapturePaused => "Live. Press REC to capture.",
        EngineState.Capturing when skippingBlank => "Skipping a blank part of the tape...",
        EngineState.Capturing => "Capturing to disk",
        EngineState.RecordPaused => "Ready. Press Play to record to tape.",
        EngineState.Recording => "Recording to tape",
        EngineState.Finished => reason switch
        {
            StopReason.Duration => "Finished: captured the requested length",
            StopReason.EndOfFiles => "Finished: all files recorded to tape",
            StopReason.SignalLost => "Finished: the signal ended",
            StopReason.DiskFull => "Stopped: the disk is almost full",
            StopReason.PictureFrozen => "Finished: the picture froze",
            _ => "Finished",
        },
        _ when !IsCaptureTool => "Choose AVI files, then press Play to record them to tape.",
        _ when _waitingForDevice => "Not connected. Turn the camcorder on in VTR (playback) mode.",
        _ => "Not connected",
    };

    private EngineState _lastState;

    private static string DeckModeText(EngineStatus s)
    {
        if (!s.CanControlDeck)
        {
            return "No deck control";
        }

        return s.DeckMode switch
        {
            DeckMode.Stopped => "Stopped",
            DeckMode.Playing => "Playing",
            DeckMode.Paused => "Paused",
            DeckMode.FastForward => "Fast forward",
            DeckMode.Rewind => "Rewind",
            DeckMode.CueForward => "Cue forward",
            DeckMode.CueReverse => "Cue reverse",
            DeckMode.Recording => "Recording",
            DeckMode.RecordPaused => "Record pause",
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
