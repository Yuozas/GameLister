using GameLister.Core.Model;
using GameLister.Core.Secrets;
using GameLister.Core.Sources;

namespace GameLister.Sources.Epic;

/// <summary>
/// Fetches an Epic account's owned games using previously stored tokens.
/// </summary>
/// <remarks>
/// Authentication is deliberately not here. Signing in needs a browser and a pasted code,
/// which cannot happen inside a concurrent background fetch — so <see cref="EpicAuthClient"/>
/// handles the one-time interactive login and this class only consumes what it stored.
/// An expired access token refreshes silently; an expired refresh token asks for a new
/// login instead of failing obscurely.
/// </remarks>
public sealed class EpicGameSource(
    EpicAuthClient auth,
    EpicLibraryClient library,
    ISecretStore secrets) : IGameSource
{
    public Platform Platform => Platform.Epic;

    public async Task<GameFetchResult> FetchOwnedGamesAsync(
        Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        var stored = secrets.Load();
        var tokens = stored.EpicFor(account.Id);

        if (tokens is null)
        {
            throw new EpicAuthException(
                $"'{account.Name}' is not signed in to Epic. " +
                "Use Accounts to authenticate it.");
        }

        if (tokens.IsExpired)
            tokens = await RefreshAndStoreAsync(account, tokens, cancellationToken)
                .ConfigureAwait(false);

        IReadOnlyList<Game> games;
        try
        {
            games = await library
                .GetOwnedGamesAsync(tokens.AccessToken, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (EpicAuthException)
        {
            // The token looked valid but Epic disagreed. Refresh once, then retry.
            tokens = await RefreshAndStoreAsync(account, tokens, cancellationToken)
                .ConfigureAwait(false);

            games = await library
                .GetOwnedGamesAsync(tokens.AccessToken, cancellationToken)
                .ConfigureAwait(false);
        }

        if (games.Count == 0)
        {
            return GameFetchResult.WithWarning(
                [],
                $"'{account.Name}' returned no games. That is possible for a new Epic " +
                "account, but it can also mean Epic changed its library format.");
        }

        return GameFetchResult.Ok(games);
    }

    private async Task<EpicTokens> RefreshAndStoreAsync(
        Account account, EpicTokens tokens, CancellationToken cancellationToken)
    {
        var session = await auth.RefreshAsync(tokens, cancellationToken).ConfigureAwait(false);

        // Persist immediately, or every run pays for a refresh it already did.
        var current = secrets.Load();
        secrets.Save(current.WithEpic(account.Id, session.Tokens));

        return session.Tokens;
    }
}
