namespace BUTR.Site.NexusMods.Domain.Exceptions;

/// <summary>
/// The identity was proven but has no account. <see cref="Ticket"/> lets registration reuse that proof when the
/// provider's proof is one-shot.
/// </summary>
public sealed class RegistrationRequiredException : NotFoundException
{
    public string Ticket { get; }

    public RegistrationRequiredException(string? message, string ticket) : base(message)
    {
        Ticket = ticket;
    }
}
