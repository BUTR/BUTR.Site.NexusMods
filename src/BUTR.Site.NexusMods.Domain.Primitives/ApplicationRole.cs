using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ApplicationRole;
using TValueType = String;

[ValueObject<TValueType>(deserializationStrictness: DeserializationStrictness.AllowKnownInstances)]
public partial record struct ApplicationRole : IHasDefaultValue<TType>, IHasMaxLength, IApiStringEnum
{
    public static readonly TType Anonymous = new(ApplicationRoleNames.Anonymous);
    public static readonly TType User = new(ApplicationRoleNames.User);
    public static readonly TType Moderator = new(ApplicationRoleNames.Moderator);
    public static readonly TType Administrator = new(ApplicationRoleNames.Administrator);
    public static readonly TType SuperAdministrator = new(ApplicationRoleNames.SuperAdministrator);

    public static TType DefaultValue => Anonymous;

    public static int MaxLength => 64;

    public bool IsStaff() => this == Moderator || this == Administrator || this == SuperAdministrator;

    // anonymous < user < moderator < administrator < superadministrator. Used to pick the highest of a
    // user's grants (the effective role). Kept in sync with the inline CASE used in SQL aggregations.
    public readonly int Precedence =>
        this == SuperAdministrator ? 4
        : this == Administrator ? 3
        : this == Moderator ? 2
        : this == User ? 1
        : 0;

    // Inverse of Precedence: maps a computed max-rank (e.g. from a SQL MAX over grants) back to a role.
    public static TType FromPrecedence(int precedence) => precedence switch
    {
        4 => SuperAdministrator,
        3 => Administrator,
        2 => Moderator,
        1 => User,
        _ => Anonymous,
    };

    private static TValueType NormalizeInput(TValueType value) => value?.ToLowerInvariant()!;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}