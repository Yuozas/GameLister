using GameLister.Core.Migration;
using GameLister.Core.Model;
using GameLister.Core.Results;
using GameLister.Core.Search;
using GameLister.Core.Storage;

namespace GameLister.App;

/// <summary>
/// Owns the in-memory library and persists every successful mutation.
/// </summary>
/// <remarks>
/// Screens mutate through this and never touch a store directly, so "did it save?" is
/// answered in exactly one place. v2.1 rebuilt its whole command handler and re-ran file
/// creation on every single loop iteration; here the library is loaded once and kept.
/// </remarks>
public sealed class LibrarySession
{
    private readonly ILibraryStore _store;

    public LibrarySession(ILibraryStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
        Current = store.Load();
    }

    public Library Current { get; private set; }

    public int TotalGames => Current.Accounts.Sum(a => a.Games.Count);

    public void Reload() => Current = _store.Load();

    public Result AddManualAccount(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure("Account name must not be empty.");

        var trimmed = name.Trim();

        // Manual accounts have no external id, so the name serves as the id.
        return Commit(Current.WithAccount(new Account(Platform.Manual, trimmed, trimmed)));
    }

    public Result RemoveAccount(Platform platform, string id)
        => Commit(Current.WithoutAccount(platform, id));

    public Result ReplaceGames(Platform platform, string id, IReadOnlyList<Game> games)
        => Commit(Current.WithGames(platform, id, games));

    public Result ImportFrom(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return Result.Failure("Folder path must not be empty.");

        // Tolerate a pasted, quoted Windows path.
        var cleaned = folder.Trim().Trim('"');

        var outcome = LegacyImporter.ImportFrom(cleaned, Current);
        if (!outcome.IsSuccess) return Result.Failure(outcome.Error!);

        Current = outcome.Value.Library;
        _store.Save(Current);

        return Result.Success();
    }

    public IReadOnlyList<SearchHit> Search(string query, int limit)
        => GameSearch.Search(Current, query, limit);

    private Result Commit(Result<Library> change)
    {
        if (!change.IsSuccess) return Result.Failure(change.Error!);

        Current = change.Value;
        _store.Save(Current);

        return Result.Success();
    }
}
