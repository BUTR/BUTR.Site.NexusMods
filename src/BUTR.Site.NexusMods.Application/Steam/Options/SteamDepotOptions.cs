using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Steam.Options;

public sealed class SteamDepotOptionsValidator : AbstractValidator<SteamDepotOptions>
{
    public SteamDepotOptionsValidator()
    {
        RuleFor(x => x.Username).NotEmpty().When(x => !string.IsNullOrEmpty(x.Password));
        RuleFor(x => x.Password).NotEmpty().When(x => !string.IsNullOrEmpty(x.Username));
    }
}

public sealed record SteamDepotOptions
{
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;

    public string RefreshTokenPath { get; init; } = string.Empty;

    /// <summary>
    /// Distinct per environment when several deployments share the account, so sessions do not kick each other.
    /// </summary>
    public uint? LoginId { get; init; }
}