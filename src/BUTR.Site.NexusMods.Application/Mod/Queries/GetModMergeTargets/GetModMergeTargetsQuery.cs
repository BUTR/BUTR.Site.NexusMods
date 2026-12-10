using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModMergeTargets;

public sealed record GetModMergeTargetsQuery(ModId ModId) : IAppQuery<List<ModMergeTargetModel>>;