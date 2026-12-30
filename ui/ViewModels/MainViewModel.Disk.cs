using WinDV.Services;

namespace WinDV.ViewModels;

// Spec: docs/spec/refactoring.md
public sealed partial class MainViewModel
{
    private long? _lastDiskCheck; // null: check at the next poll

    // DV is about 3.6 MB/s of video and audio; type-2 AVIs carry the audio a
    // second time. Every Nth frame divides the rate.
    private const double DvBytesPerSecond = 3_800_000;
    private static readonly TimeSpan DiskCheckInterval = TimeSpan.FromSeconds(2);

    // Matches windv::kDiskReserveBytes: the engine stops capturing below it.
    private const long ReserveBytes = 256L * 1024 * 1024;

    // Free space where captures go, and roughly how much DV fits. Only shown on
    // the capture tab; checked every couple of seconds, not on every poll.
    private void UpdateDiskSpace()
    {
        if (!IsCaptureTool)
        {
            DiskText = "";
            return;
        }
        long now = Environment.TickCount64;
        if (_lastDiskCheck is { } last && now - last < DiskCheckInterval.TotalMilliseconds)
        {
            return;
        }

        _lastDiskCheck = now;

        long? free = DiskSpace.FreeBytesFor(CapturePath.BaseFor(CaptureFile));
        if (free is null)
        {
            DiskText = "";
            return;
        }
        double bytesPerSecond = DvBytesPerSecond / Math.Max(_settings.EveryNth, 1);
        var left = TimeSpan.FromSeconds(Math.Max(0, (free.Value - ReserveBytes) / bytesPerSecond));
        DiskText = Strings.DiskFree(DiskSpace.FormatBytes(free.Value), DiskSpace.FormatDuration(left));
        IsDiskLow = left < TimeSpan.FromMinutes(15);
    }
}
