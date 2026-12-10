using BUTR.Site.NexusMods.Domain.Entities.Json;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.ModuleManifests;

/// <summary>A manifest the parsing service reported, checked again here before it is stored.</summary>
internal sealed record ValidatedModuleManifest
{
    public required ModuleId ModuleId { get; init; }
    public required ModuleVersion Version { get; init; }
    public required ModManifest GenericManifest { get; init; }
    public required JsonDocument FullManifest { get; init; }
}

/// <summary>
/// Reads a <see cref="ModParseResponse"/> as untrusted input: whatever the parsing side did, only well-formed manifests
/// within the size limits come out, and errors come back as exceptions with the messages the parsing side produced.
/// </summary>
internal static class ModParseResults
{
    public const int MaxManifests = 10_000;
    public const int MaxErrors = 10_000;
    public const int MaxTextLength = 4096;
    public const int MaxManifestJsonLength = 16 * 1024 * 1024;

    // Rimworld's About.xml maps to nested objects and lists; the XML itself is capped at 64 levels.
    private static readonly JsonDocumentOptions ManifestJsonOptions = new() { MaxDepth = 256 };

    public static (List<ValidatedModuleManifest> Manifests, List<Exception> Exceptions) Read(ModParseResponse response)
    {
        var manifests = new List<ValidatedModuleManifest>();
        var exceptions = new List<Exception>();

        foreach (var error in (response.Errors ?? []).Take(MaxErrors))
            exceptions.Add(error is null ? new InvalidOperationException("The parsing service reported an empty error.") : ParseErrors.ToException(error));
        if (response.Errors?.Count > MaxErrors)
            exceptions.Add(new InvalidOperationException($"The parsing service reported {response.Errors.Count} errors; only the first {MaxErrors} are kept."));

        var models = response.Manifests ?? [];
        if (models.Count > MaxManifests)
        {
            exceptions.Add(new InvalidOperationException($"The parsing service reported {models.Count} manifests, over the {MaxManifests} limit."));
            return (manifests, exceptions);
        }

        foreach (var model in models)
        {
            if (TryValidate(model, out var manifest, out var error))
                manifests.Add(manifest);
            else
                exceptions.Add(new InvalidOperationException($"The parsing service returned an invalid manifest: {error}"));
        }
        return (manifests, exceptions);
    }

    public static Exception Failure(ModParseResponse response) => response.Failure is { } failure
        ? ParseErrors.ToException(failure)
        : new InvalidOperationException("The parsing service reported a failure without details.");

    public static string Diagnostics(ModParseResponse response) => Clip(response.Diagnostics ?? string.Empty, MaxTextLength);

    public static string? FileName(ModParseResponse response) => response.FileName is { } fileName ? Clip(fileName, 260) : null;

    /// <summary>What the parse has spent; never less than what was spent before the call.</summary>
    public static ParseBudgetUsage BudgetSpent(ModParseResponse response, ParseBudgetUsage? before)
    {
        var spent = response.BudgetSpent ?? ParseBudgetUsage.None;
        before ??= ParseBudgetUsage.None;
        return new ParseBudgetUsage(
            Math.Max(spent.Entries, before.Entries),
            Math.Max(spent.Bytes, before.Bytes),
            Math.Max(spent.ParseTimeMilliseconds, before.ParseTimeMilliseconds));
    }

    internal static bool TryValidate(ParsedManifestModel? model, [NotNullWhen(true)] out ValidatedModuleManifest? manifest, [NotNullWhen(false)] out string? error)
    {
        manifest = null;
        if (model is null)
        {
            error = "empty entry";
            return false;
        }
        if (string.IsNullOrWhiteSpace(model.ModuleId) || HasNul(model.ModuleId) || !ModuleId.TryFrom(model.ModuleId, out var moduleId))
        {
            error = "blank, malformed or overlong module id";
            return false;
        }
        if (model.Version is null || HasNul(model.Version) || !ModuleVersion.TryFrom(model.Version, out var version))
        {
            error = $"malformed or overlong version for '{moduleId}'";
            return false;
        }
        if (model.Name is null || model.Name.Length > MaxTextLength || HasNul(model.Name) || model.Url is { Length: > MaxTextLength } || HasNul(model.Url))
        {
            error = $"malformed or overlong name or url for '{moduleId}'";
            return false;
        }
        if (model.Manifest.ValueKind != JsonValueKind.Object)
        {
            error = $"the manifest of '{moduleId}' is not a JSON object";
            return false;
        }

        var raw = model.Manifest.GetRawText();
        // Postgres rejects NUL in text and jsonb; in JSON it is the \u0000 escape.
        if (raw.Length > MaxManifestJsonLength || raw.Contains(@"\u0000", StringComparison.OrdinalIgnoreCase))
        {
            error = $"the manifest of '{moduleId}' is overlong or holds a NUL character";
            return false;
        }

        JsonDocument fullManifest;
        try
        {
            fullManifest = JsonDocument.Parse(raw, ManifestJsonOptions);
        }
        catch (JsonException e)
        {
            error = $"the manifest of '{moduleId}' is not readable JSON ({e.Message})";
            return false;
        }

        manifest = new ValidatedModuleManifest
        {
            ModuleId = moduleId,
            Version = version,
            GenericManifest = new ModManifest
            {
                ModuleId = moduleId,
                Name = model.Name,
                Version = version,
                Url = model.Url,
                IsOfficial = model.IsOfficial,
                IsSingleplayer = model.IsSingleplayer,
                IsMultiplayer = model.IsMultiplayer,
                UpdateInfo = null,
                AdditionalData = [],
            },
            FullManifest = fullManifest,
        };
        error = null;
        return true;
    }

    private static bool HasNul(string? value) => value is not null && value.Contains('\0');

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];
}
