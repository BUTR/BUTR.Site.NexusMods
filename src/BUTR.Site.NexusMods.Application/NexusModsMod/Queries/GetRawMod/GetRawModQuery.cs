using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Queries.GetRawMod;

public sealed record GetRawModQuery(
    NexusModsModId NexusModsModId) : IAppQuery<RawNexusModsModModel>;