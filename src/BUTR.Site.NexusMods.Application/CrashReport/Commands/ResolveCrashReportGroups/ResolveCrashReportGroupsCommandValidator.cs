using BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroups;

// Fingerprints are checked one by one in the handler, so one malformed value does not fail the batch.
[ScopedService<IValidator<ResolveCrashReportGroupsCommand>>]
internal sealed class ResolveCrashReportGroupsCommandValidator : AbstractValidator<ResolveCrashReportGroupsCommand>
{
    public ResolveCrashReportGroupsCommandValidator()
    {
        RuleFor(x => x.Fingerprints)
            .Must(x => x.Count is > 0 and <= ResolveCrashReportGroupsCommand.MaxFingerprints)
            .WithMessage($"Give between 1 and {ResolveCrashReportGroupsCommand.MaxFingerprints} fingerprints.");

        RuleFor(x => x.Status).IsInEnum();

        RuleFor(x => x.Comment)
            .MaximumLength(UpdateCrashReportCommandValidator.MaxCommentLength).WithMessage($"Comment cannot be longer than {UpdateCrashReportCommandValidator.MaxCommentLength} characters.");
    }
}
