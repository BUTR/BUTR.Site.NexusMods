using BUTR.Site.NexusMods.Domain.Primitives;

using System.Reflection;

namespace BUTR.Site.NexusMods.Domain.Utils;

public static class VogenUtils
{
    private static readonly Dictionary<Type, object?> _delegates = new();
    private static readonly Dictionary<Type, int?> _maxLengths = new();

    public static bool TryGetMaxLength(Type type, out int maxLength)
    {
        var vogenType = Nullable.GetUnderlyingType(type) ?? type;

        if (_maxLengths.TryGetValue(vogenType, out var cached))
        {
            maxLength = cached ?? 0;
            return cached is not null;
        }

        if (vogenType.IsAssignableTo(typeof(IHasMaxLength)))
        {
            maxLength = (int) typeof(VogenUtils).GetMethod(nameof(GetMaxLength), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(vogenType).Invoke(null, null)!;
            _maxLengths.TryAdd(vogenType, maxLength);
            return true;
        }

        _maxLengths.TryAdd(vogenType, null);
        maxLength = 0;
        return false;
    }

    private static int GetMaxLength<T>() where T : IHasMaxLength => T.MaxLength;

    public static bool TryGetVogenDefaultValue(Type vogenType, out object? defaultValue)
    {
        if (_delegates.TryGetValue(vogenType, out defaultValue))
            return true;

        if (vogenType.GetInterfaces().FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IVogen<,>)) is { } vogen)
        {
            var genericArgs = vogen.GenericTypeArguments;
            if (vogenType.IsAssignableTo(typeof(IHasDefaultValue<>)))
            {
                defaultValue = typeof(VogenUtils).GetMethod("GetDefaultValue", BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(genericArgs[0], genericArgs[1]).Invoke(null, null);
                _delegates.TryAdd(vogenType, defaultValue);
                return true;
            }
            defaultValue = typeof(VogenUtils).GetMethod("GetValue", BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(genericArgs[0], genericArgs[1]).Invoke(null, null);
            _delegates.TryAdd(vogenType, defaultValue);
            return true;
        }

        defaultValue = null;
        return false;
    }

    private static TVogen GetDefaultValue<TVogen, TValueObject>() where TVogen : IVogen<TVogen, TValueObject>, IHasDefaultValue<TVogen> => TVogen.DefaultValue;
    private static TVogen GetValue<TVogen, TValueObject>() where TVogen : IVogen<TVogen, TValueObject> => TVogen.From(default!);


    public static Type ConvertValueObject(Type type)
    {
        if (type.GetInterfaces().FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IVogen<,>)) is { } vogen)
        {
            if (vogen.GetGenericArguments() is [_, { } valueObject])
                type = valueObject;
        }

        return type;
    }
}