using BUTR.Site.NexusMods.Application.Validation;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Steam.Options;

public sealed class SteamAPIOptionsValidator : AbstractValidator<SteamAPIOptions>
{
    public SteamAPIOptionsValidator()
    {
        RuleFor(x => x.APIKey).NotEmpty();
        RuleFor(x => x.Realm).NotEmpty().IsUri();
        RuleFor(x => x.RedirectUri).NotEmpty().IsUri();
    }
}

public sealed record SteamAPIOptions
{
    public string APIKey { get; init; } = string.Empty;
    public string Realm { get; init; } = string.Empty;
    public string RedirectUri { get; init; } = string.Empty;
}