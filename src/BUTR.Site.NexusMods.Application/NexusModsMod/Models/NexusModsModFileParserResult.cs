using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Models;

internal sealed record NexusModsModFileParserResult
{
    [MemberNotNullWhen(false, nameof(Exception))]
    public bool IsSuccess => Exception is null;

    public required ValidatedModuleManifest? Manifest { get; init; }
    public required NexusModsFileId FileId { get; init; }
    public required Instant Uploaded { get; init; }
    public required Exception? Exception { get; init; }

    // The file could not be attempted for a reason that clears on its own (the repacked object is not published yet).
    // Carries an Exception for reporting, but the processor must not record it as a failed attempt.
    public bool Deferred { get; init; }
}