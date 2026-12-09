using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

/// <summary>
/// Shared <see cref="Validation"/> building blocks so string-backed primitives can enforce
/// their <see cref="IHasMaxLength.MaxLength"/> with a single one-liner.
/// </summary>
public static class VogenValidations
{
    public static Validation MaxLength(string? value, int maxLength) => value is null || value.Length <= maxLength
        ? Validation.Ok
        : Validation.Invalid($"Value exceeds the maximum length of {maxLength} characters.");
}