namespace GameLister.Sources.Steam;

public static class SteamId
{
    private const int SteamId64Length = 17;

    /// <summary>
    /// A SteamID64 is a 17-digit number.
    /// </summary>
    /// <remarks>
    /// Validating when the account is created means a bad id is rejected as you type it,
    /// rather than throwing from <c>long.Parse(account.Id ?? "")</c> partway through a
    /// fetch and being swallowed by a blanket catch, as it was in v2.1.
    /// </remarks>
    public static bool IsValid(string? id) =>
        !string.IsNullOrWhiteSpace(id)
        && id.Length == SteamId64Length
        && id.All(char.IsAsciiDigit);
}
