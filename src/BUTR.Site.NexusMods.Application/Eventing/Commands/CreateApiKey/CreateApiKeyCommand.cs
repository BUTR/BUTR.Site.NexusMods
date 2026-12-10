using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Models;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CreateApiKey;

public sealed record CreateApiKeyCommand(string Name) : IAppCommand<CreatedApiKeyModel>;