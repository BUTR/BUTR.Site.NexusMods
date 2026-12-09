namespace BUTR.Site.NexusMods.Querying;

/// <summary>
/// Excludes a projected member from client-sent filters and sorts; such names are ignored like unknown ones.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotQueryableAttribute : Attribute;
