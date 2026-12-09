namespace BUTR.Site.NexusMods.Domain.Primitives;

public interface IVogen<TType, TValueType>
{
    static abstract TType From(TValueType value);
}