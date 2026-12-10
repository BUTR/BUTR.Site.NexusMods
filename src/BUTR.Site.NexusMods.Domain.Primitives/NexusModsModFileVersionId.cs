using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsModFileVersionId;
using TValueType = Int64;

// Global v3 mod file version id (v1 `uid`); NexusModsFileId is the game-scoped one.
[ValueObject<TValueType>]
public readonly partial record struct NexusModsModFileVersionId;