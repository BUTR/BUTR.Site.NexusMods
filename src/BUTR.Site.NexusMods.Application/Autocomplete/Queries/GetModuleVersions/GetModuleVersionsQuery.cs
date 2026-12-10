using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleVersions;

/// <summary>
/// Version suggestions. Pass <paramref name="ModuleId"/> to get only versions that module has: without it
/// the versions come from a set spanning every module, so pairing them with a module id can yield
/// combinations that match no crash report.
/// </summary>
public sealed record GetModuleVersionsQuery(
    string ModuleVersion,
    string? ModuleId = null) : IAppQuery<List<ModuleVersion>?>;