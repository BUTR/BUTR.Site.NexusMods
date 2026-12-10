using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.DetachIntegration;

public sealed record DetachIntegrationCommand(
    IntegrationType IntegrationType) : IAppCommand;