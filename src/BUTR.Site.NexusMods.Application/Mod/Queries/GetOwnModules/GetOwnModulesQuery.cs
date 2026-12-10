using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetOwnModules;

/// <summary>
/// The caller's own mods and the module ids that make a crash report theirs: the same listings and modules that grant
/// crash-report visibility to a non-staff account. Staff see every report, but this still answers with their own links.
/// </summary>
public sealed record GetOwnModulesQuery : IAppQuery<OwnModulesModel>;
