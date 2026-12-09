namespace BUTR.Site.NexusMods.Domain.Exceptions;

/// <summary>A service the request depends on is down or busy; the caller may try again after <see cref="RetryAfter"/>.</summary>
public class ServiceUnavailableException : DomainException
{
    public TimeSpan RetryAfter { get; }

    public ServiceUnavailableException(string? message, TimeSpan retryAfter) : base(message)
    {
        RetryAfter = retryAfter;
    }
}
