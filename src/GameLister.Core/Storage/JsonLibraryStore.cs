using System.Text.Json;
using System.Text.Json.Serialization;
using GameLister.Core.Model;

namespace GameLister.Core.Storage;

/// <summary>
/// Persists the library as human-readable JSON, written atomically.
/// </summary>
public sealed class JsonLibraryStore : ILibraryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public JsonLibraryStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public JsonLibraryStore() : this(AppPaths.LibraryFile)
    {
    }

    public Library Load()
    {
        if (!File.Exists(_path)) return new Library();

        try
        {
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<Library>(json, Options) ?? new Library();
        }
        catch (JsonException exception)
        {
            throw new LibraryStorageException(
                $"'{_path}' is not a valid library file. It has not been modified.", exception);
        }
        catch (IOException exception)
        {
            throw new LibraryStorageException($"Could not read '{_path}'.", exception);
        }
    }

    /// <summary>
    /// Serializes fully to a string, writes a temp file, then atomically moves it over
    /// the destination.
    /// </summary>
    /// <remarks>
    /// A failure at any point leaves the existing library untouched. v2.1 used
    /// <c>File.Create</c>, which truncates the destination before serializing, so a
    /// crash mid-write destroyed the file. Serializing before touching the filesystem
    /// means even a serialization failure never creates a partial file.
    /// </remarks>
    public void Save(Library library)
    {
        ArgumentNullException.ThrowIfNull(library);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var temporary = _path + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(library, Options);
            File.WriteAllText(temporary, json);
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
            // Best-effort cleanup. The destination file is already safe either way.
        }
    }
}
