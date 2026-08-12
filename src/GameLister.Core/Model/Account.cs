namespace GameLister.Core.Model;

/// <summary>
/// An account owning games on one platform.
/// </summary>
/// <remarks>
/// Identity is (<see cref="Platform"/>, <see cref="Id"/>) — never <see cref="Name"/>.
/// v2.1 keyed accounts on name alone, so the same display name could not exist on two
/// platforms, and renaming an account orphaned its games.
/// For <see cref="Platform.Manual"/> accounts there is no external id, so Id is the name.
/// </remarks>
/// <param name="Id">SteamID64, Epic account id, or the account name for manual accounts.</param>
public sealed record Account(Platform Platform, string Id, string Name);
