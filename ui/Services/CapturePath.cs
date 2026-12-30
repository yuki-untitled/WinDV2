using WinDV.Interop;

namespace WinDV.Services;

// Spec: docs/spec/default-filename.md
/// <summary>Where a capture goes, from what was typed in "Save to".</summary>
internal static class CapturePath
{
    /// <summary>
    /// The base the engine names files from. A folder comes back ending in a
    /// separator, which makes the date the whole name; an empty field means the
    /// user's Videos folder. Anything else is a folder and name, as typed.
    /// </summary>
    public static string BaseFor(string saveTo)
    {
        string text = saveTo.Trim();
        if (text.Length == 0)
        {
            return AsFolder(VideosFolder());
        }

        return Directory.Exists(text) ? AsFolder(text) : text;
    }

    /// <summary>
    /// The name Browse starts with. A save dialog won't accept an empty one, so
    /// "no name" is offered as a marker; "capture" is what Browse used to fill in.
    /// </summary>
    public static string SuggestedName(string saveTo)
    {
        string name = Path.GetFileName(BaseFor(saveTo));
        return name.Length == 0 || name.Equals("capture", StringComparison.OrdinalIgnoreCase)
            ? Strings.DateName
            : name;
    }

    /// <summary>What "Save to" becomes for the file chosen in Browse.</summary>
    public static string FromPicked(string file)
    {
        string chosen = DvEngine.CaptureBase(file);
        return Path.GetFileName(chosen) == Strings.DateName
            ? AsFolder(Path.GetDirectoryName(chosen) ?? ".") // the marker was kept: just the folder
            : chosen;
    }

    private static string VideosFolder()
    {
        string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos,
            Environment.SpecialFolderOption.Create);
        return videos.Length > 0 ? videos : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private static string AsFolder(string path) =>
        Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
}
