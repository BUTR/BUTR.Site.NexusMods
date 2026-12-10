namespace BUTR.Site.NexusMods.Application.Steam;

/// <summary>
/// The Steam depot session cannot be established (Steam Guard, bad credentials, throttle, no
/// connection). Infrastructure-level: callers should stop the run instead of retrying per item,
/// and must not record per-item failure markers for it.
/// </summary>
public sealed class SteamDepotUnavailableException : Exception
{
    public SteamDepotUnavailableException(string message) : base(message) { }
    public SteamDepotUnavailableException(string message, Exception innerException) : base(message, innerException) { }
}