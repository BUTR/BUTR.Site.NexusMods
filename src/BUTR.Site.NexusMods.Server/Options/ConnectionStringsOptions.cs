using FluentValidation;

namespace BUTR.Site.NexusMods.Server.Options;

internal sealed class ConnectionStringsOptionsValidator : AbstractValidator<ConnectionStringsOptions>
{
    public ConnectionStringsOptionsValidator()
    {
        RuleFor(static x => x.Main).NotEmpty();
        RuleFor(static x => x.Replica).NotEmpty();
    }
}

public sealed record ConnectionStringsOptions
{
    public required string Main { get; init; }
    public required string Replica { get; init; }
}