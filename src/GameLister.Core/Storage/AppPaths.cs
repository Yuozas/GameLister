namespace GameLister.Core.Storage;

/// <summary>
/// Resolves GameLister's data files.
/// </summary>
/// <remarks>
/// Everything resolves from the executable's own directory, never the current working
/// directory. v2.1 used bare filenames, so launching from a shortcut or from any other
/// directory silently created a fresh empty library instead of finding the real one.
/// Keeping data beside the exe is deliberate: the whole app stays one movable folder.
/// </remarks>
public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string LibraryFile => Path.Combine(BaseDirectory, "library.json");

    public static string SecretsFile => Path.Combine(BaseDirectory, "secrets.dat");
}
