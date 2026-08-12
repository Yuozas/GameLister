using GameLister.Core.Sources;

namespace GameLister.Sources.Steam;

public sealed class SteamApiException : GameSourceException
{
    public SteamApiException()
    {
    }

    public SteamApiException(string message) : base(message)
    {
    }

    public SteamApiException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
