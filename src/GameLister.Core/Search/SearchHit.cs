using GameLister.Core.Model;

namespace GameLister.Core.Search;

/// <summary>How a game matched a query. Lower values rank higher.</summary>
public enum MatchKind
{
    Exact = 0,
    StartsWith = 1,
    Contains = 2,
    AllWords = 3,

    /// <summary>The query matched the initials of the title, as in "gta".</summary>
    Acronym = 4,

    /// <summary>
    /// The query threaded through the title in order, as in "bfv" for Battlefield V.
    /// </summary>
    Subsequence = 5,

    Fuzzy = 6,
}

/// <summary>One ranked search result, and which account owns it.</summary>
public sealed record SearchHit(Game Game, Account Account, MatchKind Kind, double Similarity);
