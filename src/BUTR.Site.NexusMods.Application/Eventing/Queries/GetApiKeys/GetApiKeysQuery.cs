using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetApiKeys;

public sealed record GetApiKeysQuery : IAppQuery<List<ApiKeyModel>>;