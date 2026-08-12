namespace GameLister.Core.Model;

/// <summary>One account together with the games it owns.</summary>
public sealed record AccountLibrary(Account Account, IReadOnlyList<Game> Games);
