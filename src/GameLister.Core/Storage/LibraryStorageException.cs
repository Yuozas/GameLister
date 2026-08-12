namespace GameLister.Core.Storage;

/// <summary>
/// A storage operation failed for a reason the user cannot correct inline.
/// </summary>
/// <remarks>
/// Typed so the UI can report what actually happened. v2.1 wrapped every command in a
/// blanket <c>catch { }</c>, so a corrupt file, a locked file and a permissions error
/// were all reported as the same useless message.
/// </remarks>
public sealed class LibraryStorageException : Exception
{
    public LibraryStorageException()
    {
    }

    public LibraryStorageException(string message) : base(message)
    {
    }

    public LibraryStorageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
