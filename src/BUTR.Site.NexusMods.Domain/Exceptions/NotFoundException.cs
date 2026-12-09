namespace BUTR.Site.NexusMods.Domain.Exceptions;

public class NotFoundException : DomainException
{
    public NotFoundException(string? message) : base(message) { }
}