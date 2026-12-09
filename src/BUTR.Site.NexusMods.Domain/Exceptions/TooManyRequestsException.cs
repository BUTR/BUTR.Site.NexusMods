namespace BUTR.Site.NexusMods.Domain.Exceptions;

public class TooManyRequestsException : DomainException
{
    public TimeSpan RetryAfter { get; }

    public TooManyRequestsException(string? message, TimeSpan retryAfter) : base(message)
    {
        RetryAfter = retryAfter;
    }
}
