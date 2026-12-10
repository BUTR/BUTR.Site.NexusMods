using BUTR.Site.NexusMods.Application.Validation;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.CrashReport.Options;

public sealed class CrashReporterOptionsValidator : AbstractValidator<CrashReporterOptions>
{
    public CrashReporterOptionsValidator()
    {
        RuleFor(x => x.Endpoint).NotEmpty().IsUri();
        RuleFor(x => x.Username).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed record CrashReporterOptions
{
    public required string Endpoint { get; init; }
    public required string Username { get; init; }
    public required string Password { get; init; }
}