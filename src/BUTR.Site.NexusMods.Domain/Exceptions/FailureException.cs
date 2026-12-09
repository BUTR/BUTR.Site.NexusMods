namespace BUTR.Site.NexusMods.Domain.Exceptions;

public class FailureException : DomainException
{
    public FailureException(string? message) : base(message) { }
}