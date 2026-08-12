using GameLister.Core.Results;

namespace GameLister.Core.Model;

/// <summary>
/// Every account and every game, across every platform, in one store.
/// </summary>
/// <remarks>
/// v2.1 kept manual and Steam games in two separate files with two separate command
/// sets, so no query could span platforms — you had to switch "lister" first. One
/// aggregate is what makes cross-platform search possible and what makes adding Epic
/// a new <c>IGameSource</c> rather than a third parallel universe.
/// Instances are immutable; every mutation returns a new <see cref="Library"/>.
/// </remarks>
public sealed class Library
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public IReadOnlyList<AccountLibrary> Accounts { get; init; } = [];

    public AccountLibrary? Find(Platform platform, string id) =>
        Accounts.FirstOrDefault(a => a.Account.Platform == platform && a.Account.Id == id);

    public Result<Library> WithAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (string.IsNullOrWhiteSpace(account.Id))
            return Result<Library>.Failure("Account id must not be empty.");

        if (string.IsNullOrWhiteSpace(account.Name))
            return Result<Library>.Failure("Account name must not be empty.");

        if (Find(account.Platform, account.Id) is not null)
            return Result<Library>.Failure(
                $"Account '{account.Name}' already exists on {account.Platform}.");

        return Result<Library>.Success(With([.. Accounts, new AccountLibrary(account, [])]));
    }

    public Result<Library> WithoutAccount(Platform platform, string id)
    {
        if (Find(platform, id) is null)
            return Result<Library>.Failure($"No such account on {platform}.");

        return Result<Library>.Success(With(
            [.. Accounts.Where(a => !(a.Account.Platform == platform && a.Account.Id == id))]));
    }

    public Result<Library> WithGames(Platform platform, string id, IReadOnlyList<Game> games)
    {
        ArgumentNullException.ThrowIfNull(games);

        if (Find(platform, id) is null)
            return Result<Library>.Failure($"No such account on {platform}.");

        // Match on identity explicitly. AccountLibrary is a record, so `==` would be
        // value equality — correct only by accident, and silently wrong the moment
        // two accounts could compare equal.
        return Result<Library>.Success(With(
        [
            .. Accounts.Select(a =>
                a.Account.Platform == platform && a.Account.Id == id
                    ? a with { Games = games }
                    : a)
        ]));
    }

    /// <summary>
    /// Unions <paramref name="other"/> into this library: accounts by (Platform, Id),
    /// games by <see cref="GameKey"/>. Idempotent — merging a library with itself is
    /// a no-op, which is what lets a re-import add no duplicates.
    /// </summary>
    public Library Merge(Library other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var merged = Accounts.ToList();

        foreach (var incoming in other.Accounts)
        {
            var index = merged.FindIndex(a =>
                a.Account.Platform == incoming.Account.Platform &&
                a.Account.Id == incoming.Account.Id);

            if (index < 0)
            {
                merged.Add(incoming);
                continue;
            }

            var games = merged[index].Games.UnionBy(incoming.Games, GameKey).ToArray();
            merged[index] = merged[index] with { Games = games };
        }

        return With(merged);
    }

    /// <summary>
    /// Prefers the platform id when present, since display titles change; falls back
    /// to a case-folded name for manually entered games, which have no id.
    /// </summary>
    private static string GameKey(Game game) =>
        game.PlatformId ?? game.Name.ToLowerInvariant();

    private Library With(IReadOnlyList<AccountLibrary> accounts) =>
        new() { SchemaVersion = SchemaVersion, Accounts = accounts };
}
