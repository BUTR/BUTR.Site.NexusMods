using BUTR.Site.NexusMods.Application.Validation;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.ModuleManifests.Options;

public sealed class ParsingOptionsValidator : AbstractValidator<ParsingOptions>
{
    public ParsingOptionsValidator()
    {
        RuleFor(x => x.Endpoint).IsUri().When(x => !string.IsNullOrEmpty(x.Endpoint));
        RuleFor(x => x.Timeout).GreaterThan(TimeSpan.Zero).When(x => x.Timeout is not null);
        RuleFor(x => x.CrashReportTimeout).GreaterThan(TimeSpan.Zero).When(x => x.CrashReportTimeout is not null);
        RuleFor(x => x.DiagnosticsTimeout).GreaterThan(TimeSpan.Zero).When(x => x.DiagnosticsTimeout is not null);
        RuleFor(x => x.MaxConcurrentRequests).GreaterThan(0);
        RuleFor(x => x.MaxConcurrentCrashReportRequests).GreaterThan(0);
        RuleFor(x => x.MaxConcurrentDiagnosticsRequests).GreaterThan(0);
    }
}

public sealed record ParsingOptions
{
    /// <summary>The parsing service's base URL. Empty: files and crash reports are parsed inside this process.</summary>
    public string Endpoint { get; init; } = string.Empty;

    /// <summary>Per mod file call; longer than the service's own per-request limit, so its answer arrives first.</summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>Per crash report call from the ingest jobs.</summary>
    public TimeSpan? CrashReportTimeout { get; init; }

    /// <summary>Per crash report call from the anonymous analyzer endpoint: a web request is waiting on it.</summary>
    public TimeSpan? DiagnosticsTimeout { get; init; }

    /// <summary>Mod file calls in flight at once from this process; at most the service's own <c>MaxConcurrentRequests</c>.</summary>
    public int MaxConcurrentRequests { get; init; } = 4;

    /// <summary>Crash report ingest calls in flight at once from this process.</summary>
    public int MaxConcurrentCrashReportRequests { get; init; } = 2;

    /// <summary>Analyzer calls in flight at once from this process; one more is answered 503 at once.</summary>
    public int MaxConcurrentDiagnosticsRequests { get; init; } = 2;

    public bool UsesService => !string.IsNullOrEmpty(Endpoint);
}
