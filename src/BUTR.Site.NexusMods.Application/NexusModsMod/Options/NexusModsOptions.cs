using BUTR.Site.NexusMods.Domain.Primitives;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Options;

public sealed class NexusModsOptionsValidator : AbstractValidator<NexusModsOptions>
{
    public NexusModsOptionsValidator()
    {
        RuleFor(x => x.ApiKey).NotEmpty();
        RuleFor(x => x.RepackGracePeriod).GreaterThanOrEqualTo(TimeSpan.Zero);
        RuleFor(x => x.RepackWaitLimit).GreaterThan(x => x.RepackGracePeriod);
    }
}

public sealed record NexusModsOptions
{
    public required NexusModsApiKey ApiKey { get; init; } = NexusModsApiKey.None;

    // With no archive to read from - neither repacked nor as uploaded - an upload younger than this is normal
    // (repack in flight): deferred quietly.
    public TimeSpan RepackGracePeriod { get; init; } = TimeSpan.FromHours(12);

    // Older than this with still nothing to read: stop waiting and treat it as a normal (counted) failure. Repacking
    // is expected within hours; a day without an object means it isn't coming (installer .exe, dropped job).
    public TimeSpan RepackWaitLimit { get; init; } = TimeSpan.FromHours(24);
}