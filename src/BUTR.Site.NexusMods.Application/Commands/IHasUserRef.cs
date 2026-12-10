using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Commands;

public interface IHasUserRef
{
    IntegrationType UserIntegrationType { get; }
    string UserId { get; }
}

public static class UserRefCommandExtensions
{
    public static UserRef ToUserRef(this IHasUserRef command) => UserRef.From(command.UserIntegrationType, command.UserId);
}