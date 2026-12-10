namespace BUTR.Site.NexusMods.Domain.Primitives;

public interface IHasRandomValueGenerator<out TVogen, out TValueObject, in TRandom>
    where TVogen : IVogen<TVogen, TValueObject>
    where TRandom : Random
{
    static abstract TVogen NewRandomValue(TRandom? random);
}