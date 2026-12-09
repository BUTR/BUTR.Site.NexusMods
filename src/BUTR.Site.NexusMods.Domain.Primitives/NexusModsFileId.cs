using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsFileId;
using TValueType = Int32;

[ValueObject<TValueType>]
public readonly partial record struct NexusModsFileId;