using BUTR.Site.NexusMods.Application.Validation;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Shared.Options;

public sealed class EmailOptionsValidator : AbstractValidator<EmailOptions>
{
    public EmailOptionsValidator()
    {
        RuleFor(x => x.Host).NotEmpty();
        RuleFor(x => x.Port).InclusiveBetween(1, 65535);
        RuleFor(x => x.FromAddress).NotEmpty().EmailAddress();
        RuleFor(x => x.FromName).NotEmpty();
        RuleFor(x => x.SiteBaseUrl).NotEmpty().IsUri();
        RuleFor(x => x.Security).IsInEnum();
    }
}

public sealed record EmailOptions
{
    public string Host { get; init; } = default!;
    public int Port { get; init; } = 587;
    public string? Username { get; init; }
    public string? Password { get; init; }
    public string FromAddress { get; init; } = default!;
    public string FromName { get; init; } = default!;

    // Legacy switch: true is StartTls, false is SslOnConnect. Security, when set, wins.
    public bool UseStartTls { get; init; } = true;

    public EmailTransportSecurity? Security { get; init; }

    public EmailTransportSecurity EffectiveSecurity =>
        Security ?? (UseStartTls ? EmailTransportSecurity.StartTls : EmailTransportSecurity.SslOnConnect);

    public string SiteBaseUrl { get; init; } = default!;
}

public enum EmailTransportSecurity
{
    StartTls,
    SslOnConnect,
    // Plain SMTP: only for a local mail sink.
    None,
}