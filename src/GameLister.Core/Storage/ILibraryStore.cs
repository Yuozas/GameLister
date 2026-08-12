using GameLister.Core.Model;

namespace GameLister.Core.Storage;

public interface ILibraryStore
{
    /// <summary>Returns an empty library when no file exists yet.</summary>
    /// <exception cref="LibraryStorageException">The file exists but cannot be read.</exception>
    Library Load();

    /// <summary>Persists the library atomically.</summary>
    void Save(Library library);
}
