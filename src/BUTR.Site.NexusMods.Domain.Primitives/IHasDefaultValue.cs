namespace BUTR.Site.NexusMods.Domain.Primitives;

public interface IHasDefaultValue<out TVogen>
{
    public static abstract TVogen DefaultValue { get; }
}