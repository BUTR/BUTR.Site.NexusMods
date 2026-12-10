namespace BUTR.Site.NexusMods.Domain.Primitives;

// Marks a Vogen string value object whose value set is finite (a fixed list of known instances, e.g. ApplicationRole).
// The OpenAPI layer surfaces implementers as a string enum of their known instance values instead of a free string,
// so generated clients get a real enum. A schema hint only; it changes nothing about the runtime value or the wire.
public interface IApiStringEnum;