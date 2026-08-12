using GameLister.Core.Migration;
using GameLister.Core.Model;
using GameLister.Core.Search;

// Verifies that a real v2.1 data folder migrates cleanly.
// Prints counts and redacted ids only — account names and SteamID64 values are never
// written out in full, because this output gets pasted into terminals and issues.

var folder = args.Length > 0 ? args[0] : ".";

var result = LegacyImporter.ImportFrom(folder, new Library());
if (!result.IsSuccess)
{
    Console.Error.WriteLine($"FAILED: {result.Error}");
    return 1;
}

var outcome = result.Value;
var library = outcome.Library;

Console.WriteLine($"Accounts imported : {outcome.AccountsImported}");
Console.WriteLine($"Games imported    : {outcome.GamesImported}");
Console.WriteLine(
    $"Steam API key     : {(outcome.SteamApiKey is null ? "not found" : "found (not printed)")}");
Console.WriteLine();

foreach (var account in library.Accounts)
{
    var id = account.Account.Id;
    var redactedId = id.Length > 6 ? $"{id[..4]}...{id[^2..]}" : "***";

    var name = account.Account.Name;
    var redactedName = name.Length > 3 ? $"{name[..2]}***" : "***";

    Console.WriteLine(
        $"  {account.Account.Platform,-6} {redactedName,-10} {redactedId,-16} {account.Games.Count,4} games");
}

Console.WriteLine();

var hits = GameSearch.Search(library, "elden");
Console.WriteLine($"Search 'elden' -> {hits.Count} hit(s), best first:");
foreach (var hit in hits.Take(5))
    Console.WriteLine($"  [{hit.Kind}] {hit.Game.Name}");

return 0;
