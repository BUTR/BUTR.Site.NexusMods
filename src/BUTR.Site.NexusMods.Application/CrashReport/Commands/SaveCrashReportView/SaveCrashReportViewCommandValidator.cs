using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.SaveCrashReportView;

[ScopedService<IValidator<SaveCrashReportViewCommand>>]
internal sealed class SaveCrashReportViewCommandValidator : AbstractValidator<SaveCrashReportViewCommand>
{
    private const int MaxPayloadLength = 64 * 1024;

    public SaveCrashReportViewCommandValidator()
    {
        RuleFor(x => x.Name).IsValidName();

        RuleFor(x => x.Payload)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Payload cannot be empty.")
            .MaximumLength(MaxPayloadLength).WithMessage($"Payload cannot be larger than {MaxPayloadLength} characters.")
            .Must(BeWellFormedJsonObject).WithMessage("Payload must be a valid JSON object.");
    }

    private static bool BeWellFormedJsonObject(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}