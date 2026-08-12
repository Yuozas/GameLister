using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.App;

public sealed record FetchOutcome(
    Account Account,
    int Added,
    int Total,
    string? Warning,
    string? Error);

/// <summary>
/// Fetches every account that has a matching source, concurrently, then saves once.
/// </summary>
/// <remarks>
/// v2.1 called SaveGame once per game, and every call read, deserialized, serialized and
/// rewrote the whole library — 236 full file rewrites for a single refresh. It also ran
/// the fetch from an <c>async void</c> command, so the command prompt reprinted while
/// HTTP was still in flight and results landed on top of whatever was being typed.
/// Here the run is genuinely awaited and the library is written exactly once.
/// </remarks>
public static class FetchService
{
    public static async Task<IReadOnlyList<FetchOutcome>> FetchAllAsync(
        LibrarySession session,
        IReadOnlyList<IGameSource> sources,
        IProgress<Account>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(sources);

        var work = session.Current.Accounts
            .Select(a => (
                a.Account,
                Source: sources.FirstOrDefault(s => s.Platform == a.Account.Platform)))
            .Where(pair => pair.Source is not null)
            .ToArray();

        if (work.Length == 0) return [];

        var results = await Task.WhenAll(work.Select(async pair =>
        {
            try
            {
                var fetched = await pair.Source!
                    .FetchOwnedGamesAsync(pair.Account, cancellationToken)
                    .ConfigureAwait(false);

                progress?.Report(pair.Account);
                return (pair.Account, Fetched: fetched, Error: (string?)null);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One account failing must never abort the rest of the run.
                progress?.Report(pair.Account);
                return (pair.Account, Fetched: (GameFetchResult?)null, Error: exception.Message);
            }
        })).ConfigureAwait(false);

        var library = session.Current;
        var outcomes = new List<FetchOutcome>();

        foreach (var (account, fetched, error) in results)
        {
            var existing = library.Find(account.Platform, account.Id);
            var before = existing?.Games.Count ?? 0;

            if (error is not null || fetched is null)
            {
                outcomes.Add(new FetchOutcome(account, 0, before, null, error));
                continue;
            }

            var merged = (existing?.Games ?? [])
                .UnionBy(fetched.Games, g => g.PlatformId ?? g.Name.ToLowerInvariant())
                .ToArray();

            var updated = library.WithGames(account.Platform, account.Id, merged);
            if (updated.IsSuccess) library = updated.Value;

            outcomes.Add(new FetchOutcome(
                account, merged.Length - before, merged.Length, fetched.Warning, null));
        }

        // A single write for the entire run.
        session.ReplaceAll(library);

        return outcomes;
    }
}
