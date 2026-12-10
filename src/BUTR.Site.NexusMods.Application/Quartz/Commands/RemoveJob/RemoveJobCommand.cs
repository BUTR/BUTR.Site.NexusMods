using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Quartz.Commands.RemoveJob;

public sealed record RemoveJobCommand(
    int JobId) : IAppCommand;