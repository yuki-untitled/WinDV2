using WinDV.Interop;

namespace WinDV.Services;

// Spec: docs/spec/refactoring.md
/// <summary>Free space for captures, and how it is worded.</summary>
internal static class DiskSpace
{
    public static long? FreeBytesFor(string fileBase)
    {
        try
        {
            string full = Path.GetFullPath(fileBase.Length > 0 ? fileBase : ".");
            string? dir = Path.GetDirectoryName(full) ?? full;
            // The capture folder may not exist yet; ask about the nearest one that does.
            while (dir is not null && !Directory.Exists(dir))
            {
                dir = Path.GetDirectoryName(dir);
            }

            if (dir is not null && NativeMethods.GetDiskFreeSpaceEx(dir, out ulong freeBytes, out _, out _))
            {
                return (long)Math.Min(freeBytes, (ulong)long.MaxValue);
            }

            return null;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException
                                      or NotSupportedException)
        {
            return null; // an unresolvable path or a half-typed name: just don't show it
        }
    }

    public static string FormatBytes(long bytes) => bytes switch
    {
        >= 1L << 40 => $"{bytes / (double)(1L << 40):0.0} TB",
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0} GB",
        _ => $"{bytes / (double)(1L << 20):0} MB",
    };

    public static string FormatDuration(TimeSpan span) =>
        span.TotalHours >= 1
            ? Strings.AboutHours(span.TotalHours)
            : Strings.AboutMinutes(Math.Floor(span.TotalMinutes));
}
