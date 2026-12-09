using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;

[ScopedService<IValidator<UpdateCrashReportCommand>>]
internal sealed class UpdateCrashReportCommandValidator : AbstractValidator<UpdateCrashReportCommand>
{
    public const int MaxCommentLength = 4000;

    public UpdateCrashReportCommandValidator()
    {
        RuleFor(x => x.Comment)
            .MaximumLength(MaxCommentLength).WithMessage($"Comment cannot be longer than {MaxCommentLength} characters.");
    }
}
