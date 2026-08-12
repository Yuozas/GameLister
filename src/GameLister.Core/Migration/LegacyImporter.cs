using System.Text.Json;
using GameLister.Core.Model;
using GameLister.Core.Results;

namespace GameLister.Core.Migration;

public sealed record LegacyImportOutcome(
    Library Library,
    string? SteamApiKey,
    int AccountsImported,
    int GamesImported,
    IReadOnlyList<string> SourceFiles);

/// <summary>
/// Imports a GameLister v2.1 data folder into the unified <see cref="Library"/>.
/// </summary>
/// <remarks>
/// Exposed as an explicit folder-taking operation rather than a first-run-only step:
/// a new build does not live in the old folder, so an exe-relative-only search would
/// silently find nothing and start empty.
/// </remarks>
public static class LegacyImporter
{
    private const string SteamFileName = "SteamGamesOwned.hahaha69joke";
    private const string ManualFileName = "GamesOwned.haha69joke";
    private const string ApiKeyFileName = "apiKey.topSecret";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Merges the v2.1 data in <paramref name="folder"/> into <paramref name="existing"/>.
    /// Idempotent — re-importing the same folder adds no duplicates. Source files are
    /// renamed to <c>*.migrated</c> rather than deleted, and only after a fully
    /// successful read, so a mis-mapping stays recoverable.
    /// </summary>
    public static Result<LegacyImportOutcome> ImportFrom(string folder, Library existing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(existing);

        if (!Directory.Exists(folder))
            return Result<LegacyImportOutcome>.Failure($"'{folder}' does not exist.");

        var steamPath = Path.Combine(folder, SteamFileName);
        var manualPath = Path.Combine(folder, ManualFileName);
        var apiKeyPath = Path.Combine(folder, ApiKeyFileName);

        var sourceFiles = new List<string>();
        var imported = new Library();

        try
        {
            if (File.Exists(steamPath))
            {
                imported = AddOwners(imported, ReadOwners(steamPath), Platform.Steam);
                sourceFiles.Add(steamPath);
            }

            if (File.Exists(manualPath))
            {
                imported = AddOwners(imported, ReadOwners(manualPath), Platform.Manual);
                sourceFiles.Add(manualPath);
            }
        }
        catch (JsonException exception)
        {
            return Result<LegacyImportOutcome>.Failure(
                $"Could not read v2.1 data: {exception.Message}");
        }

        string? apiKey = null;

        if (File.Exists(apiKeyPath))
        {
            try
            {
                var properties = JsonSerializer.Deserialize<LegacyProperties>(
                    File.ReadAllText(apiKeyPath), Options);

                apiKey = string.IsNullOrWhiteSpace(properties?.Key) ? null : properties.Key;
                sourceFiles.Add(apiKeyPath);
            }
            catch (JsonException)
            {
                // A broken key file must not block an otherwise good library import.
            }
        }

        if (sourceFiles.Count == 0)
            return Result<LegacyImportOutcome>.Failure($"Found no v2.1 data in '{folder}'.");

        var merged = existing.Merge(imported);

        foreach (var file in sourceFiles)
            TryRename(file);

        return Result<LegacyImportOutcome>.Success(new LegacyImportOutcome(
            merged,
            apiKey,
            imported.Accounts.Count,
            imported.Accounts.Sum(a => a.Games.Count),
            sourceFiles));
    }

    private static LegacyGamesOwner[] ReadOwners(string path) =>
        JsonSerializer.Deserialize<LegacyGamesOwner[]>(File.ReadAllText(path), Options) ?? [];

    private static Library AddOwners(
        Library library, LegacyGamesOwner[] owners, Platform platform)
    {
        foreach (var owner in owners)
        {
            var name = owner.Account?.Name;
            if (string.IsNullOrWhiteSpace(name)) continue;

            // Steam accounts carry a SteamID64. Manual accounts have no external id,
            // so they are keyed by name.
            var id = platform == Platform.Steam ? owner.Account?.Id : name;
            if (string.IsNullOrWhiteSpace(id)) continue;

            var added = library.WithAccount(new Account(platform, id, name));
            if (!added.IsSuccess) continue;

            var games = (owner.Games ?? [])
                .Select(g => g.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => new Game(n!))
                .ToArray();

            library = added.Value.WithGames(platform, id, games).Value;
        }

        return library;
    }

    private static void TryRename(string path)
    {
        try
        {
            File.Move(path, path + ".migrated", overwrite: true);
        }
        catch (IOException)
        {
            // The import already succeeded; leaving the original in place is safe.
        }
    }
}
