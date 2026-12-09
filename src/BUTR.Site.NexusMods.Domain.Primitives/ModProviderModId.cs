using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModProviderModId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModProviderModId : IHasMaxLength
{
    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static implicit operator TType(NexusModsModId modId) => From(modId.Value.ToString());
    public static implicit operator TType(SteamWorkshopModId modId) => From(modId.Value);
    public static implicit operator TType(GitHubRepositoryId repositoryId) => From(repositoryId.Value);

    public static readonly TType None = new("0");
}