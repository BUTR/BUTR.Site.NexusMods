namespace BUTR.Site.NexusMods.Domain.Exceptions;

public class CriticalFailureException : DomainException
{
    public CriticalFailureException(string? message) : base(message) { }
}