using BUTR.Site.NexusMods.Application.Validation;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.NexusMods.Options;

public sealed class NexusModsUsersOptionsValidator : AbstractValidator<NexusModsUsersOptions>
{
    public NexusModsUsersOptionsValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.RedirectUri).NotEmpty().IsUri();
    }
}

public sealed record NexusModsUsersOptions
{
    public required string ClientId { get; init; }
    public required string RedirectUri { get; init; }
}