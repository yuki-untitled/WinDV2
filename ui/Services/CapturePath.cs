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

    private static string VideosFolder()
    {
        string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos,
            Environment.SpecialFolderOption.Create);
        return videos.Length > 0 ? videos : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private static string AsFolder(string path) =>
        Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
}
