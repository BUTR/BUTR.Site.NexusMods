namespace BUTR.Site.NexusMods.Domain.Exceptions;

public class AccessDeniedException : DomainException
{
    public AccessDeniedException(string? message) : base(message) { }
}