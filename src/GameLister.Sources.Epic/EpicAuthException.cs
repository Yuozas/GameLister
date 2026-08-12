using GameLister.Core.Sources;

namespace GameLister.Sources.Epic;

/// <summary>
/// Epic refused a login, a token exchange, or a refresh.
/// </summary>
/// <remarks>
/// Distinct from a general <see cref="GameSourceException"/> because the remedy is
/// specific and actionable: sign in again.
/// </remarks>
public sealed class EpicAuthException : GameSourceException
{
    public EpicAuthException()
    {
    }

    public EpicAuthException(string message) : base(message)
    {
    }

    public EpicAuthException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
