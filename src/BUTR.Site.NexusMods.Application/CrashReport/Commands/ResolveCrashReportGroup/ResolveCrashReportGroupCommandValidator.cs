using BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;

[ScopedService<IValidator<ResolveCrashReportGroupCommand>>]
internal sealed class ResolveCrashReportGroupCommandValidator : AbstractValidator<ResolveCrashReportGroupCommand>
{
    public const int MaxFingerprintLength = 32;

    public ResolveCrashReportGroupCommandValidator()
    {
        RuleFor(x => x.Fingerprint)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(MaxFingerprintLength).WithMessage($"Fingerprint cannot be longer than {MaxFingerprintLength} characters.")
            .Matches("^[0-9A-Za-z]*$").WithMessage("Fingerprint can only contain letters and digits.");

        RuleFor(x => x.Comment)
            .MaximumLength(UpdateCrashReportCommandValidator.MaxCommentLength).WithMessage($"Comment cannot be longer than {UpdateCrashReportCommandValidator.MaxCommentLength} characters.");
    }
}
