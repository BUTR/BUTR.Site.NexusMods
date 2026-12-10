using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed record CrashReportDto
{
    public required TenantId TenantId { get; init; }
    public required CrashReportId Id { get; init; }
    public required CrashReportVersion Version { get; init; }
    public required GameVersion GameVersion { get; init; }
    public required string Exception { get; init; }
    public required CrashReportUrl Url { get; init; }
    public required Instant CreatedAt { get; init; }

    public CrashReportToMetadataEntity? Metadata { get; init; }
    public ICollection<CrashReportToFileIdEntity> Files { get; init; } = [];
    public ICollection<CrashReportToModuleEntity> Modules { get; init; } = [];
    public ICollection<CrashReportToExceptionTypeEntity> Exceptions { get; init; } = [];
    public ICollection<AppUserCrashReportFeedbackEntity> UserFeedbacks { get; init; } = [];
}

public sealed partial class CrashReportEntity : TenantWithEvents
{
    public static CrashReportEntity Create(CrashReportDto dto)
    {
        var entity = new CrashReportEntity
        {
            TenantId = dto.TenantId,
            Id = dto.Id,
            Version = dto.Version,
            GameVersion = dto.GameVersion,
            Exception = dto.Exception,
            Url = dto.Url,
            CreatedAt = dto.CreatedAt,
            Metadata = dto.Metadata,
        };
        entity._files.AddRange(dto.Files);
        entity._modules.AddRange(dto.Modules);
        entity._exceptions.AddRange(dto.Exceptions);
        entity._userFeedbacks.AddRange(dto.UserFeedbacks);

        entity.AddDomainEvent(new CrashReportCreatedEvent(entity));
        return entity;
    }

    [IsIdentity]
    public required CrashReportId Id { get; init; }

    public required CrashReportVersion Version { get; init; }

    public required GameVersion GameVersion { get; init; }

    public required string Exception { get; init; }

    public required CrashReportUrl Url { get; init; }

    public required Instant CreatedAt { get; init; }

    public CrashReportToMetadataEntity? Metadata { get; init; }

    private readonly List<CrashReportToFileIdEntity> _files = [];
    public IReadOnlyCollection<CrashReportToFileIdEntity> Files => _files;

    private readonly List<CrashReportToModuleEntity> _modules = [];
    public IReadOnlyCollection<CrashReportToModuleEntity> Modules => _modules;

    private readonly List<CrashReportToExceptionTypeEntity> _exceptions = [];
    public IReadOnlyCollection<CrashReportToExceptionTypeEntity> Exceptions => _exceptions;

    private readonly List<AppUserCrashReportFeedbackEntity> _userFeedbacks = [];
    public IReadOnlyCollection<AppUserCrashReportFeedbackEntity> UserFeedbacks => _userFeedbacks;
}