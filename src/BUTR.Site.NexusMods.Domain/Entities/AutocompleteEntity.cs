using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed record AutocompleteDto
{
    public required TenantId TenantId { get; init; }
    public required string Type { get; init; }
    public required string Value { get; init; }
}

public sealed partial class AutocompleteEntity : TenantWithEvents
{
    public static AutocompleteEntity Create(AutocompleteDto dto)
    {
        var entity = new AutocompleteEntity
        {
            TenantId = dto.TenantId,
            Id = Guid.CreateVersion7(),
            Type = dto.Type,
            Value = dto.Value,
        };

        return entity;
    }

    [IsIdentity]
    public Guid Id { get; init; }

    public required string Type { get; init; }
    public required string Value { get; init; }
}