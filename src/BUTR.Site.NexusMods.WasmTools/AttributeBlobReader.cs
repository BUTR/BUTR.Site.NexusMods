using System.Buffers.Binary;
using System.Text;

using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Metadata.Tables;

namespace BUTR.Site.NexusMods.WasmTools;

/// <summary>
/// Reads the string arguments of a custom attribute blob (ECMA-335 II.23.3) without the referenced assemblies.
/// The blob does not record the width of an enum argument, so an enum whose type is not defined in the module is
/// read with each possible width until the whole blob parses; one enum type keeps one width within a blob.
/// </summary>
internal sealed class AttributeBlobReader
{
    private static readonly int[] EnumWidths = [4, 1, 2, 8];
    private const int MaxAttempts = 256;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly UTF8Encoding LenientUtf8 = new(false, false);

    private readonly Dictionary<string, int> _localEnumWidths;

    public AttributeBlobReader(ModuleDefinition module)
    {
        _localEnumWidths = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var type in module.GetAllTypes())
            if (type.IsEnum && type.GetEnumUnderlyingType() is { } underlying && Width(underlying.ElementType) is { } width)
                _localEnumWidths[SerializedName(type)] = width;
    }

    /// <summary>String fixed arguments, then string properties, then string fields; null if the blob never parses.</summary>
    public List<string>? ReadStrings(byte[] blob, IList<TypeSignature> parameterTypes)
    {
        // Strict UTF-8 first: an invalid string is the most common sign of a wrong width.
        foreach (var encoding in new[] { StrictUtf8, LenientUtf8 })
        {
            var assigned = new Dictionary<string, int>(StringComparer.Ordinal);
            var unknown = new List<string>();
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var parse = new Parse(this, blob, encoding, assigned, unknown);
                if (parse.Run(parameterTypes))
                    return [.. parse.Fixed, .. parse.Properties, .. parse.Fields];
                if (!NextAssignment(assigned, unknown))
                    break;
            }
        }
        return null;
    }

    // Odometer over the widths of the enum types seen so far; a parse that meets a new enum type gives it the first width.
    private static bool NextAssignment(Dictionary<string, int> assigned, List<string> unknown)
    {
        for (var i = unknown.Count - 1; i >= 0; i--)
        {
            var next = Array.IndexOf(EnumWidths, assigned[unknown[i]]) + 1;
            if (next < EnumWidths.Length)
            {
                assigned[unknown[i]] = EnumWidths[next];
                for (var j = i + 1; j < unknown.Count; j++)
                    assigned[unknown[j]] = EnumWidths[0];
                return true;
            }
        }
        return false;
    }

    private static int? Width(ElementType type) => type switch
    {
        ElementType.Boolean or ElementType.I1 or ElementType.U1 => 1,
        ElementType.Char or ElementType.I2 or ElementType.U2 => 2,
        ElementType.I4 or ElementType.U4 or ElementType.R4 => 4,
        ElementType.I8 or ElementType.U8 or ElementType.R8 => 8,
        _ => null,
    };

    // The form serialized attribute blobs use for type names: "Namespace.Outer+Nested", without the assembly.
    private static string SerializedName(ITypeDefOrRef type) => type.DeclaringType is { } declaring
        ? $"{SerializedName(declaring)}+{type.Name}"
        : string.IsNullOrEmpty(type.Namespace) ? type.Name ?? "" : $"{type.Namespace}.{type.Name}";

    private static string WithoutAssembly(string typeName)
    {
        var comma = typeName.IndexOf(',');
        return (comma < 0 ? typeName : typeName[..comma]).Trim();
    }

    private sealed class Parse(AttributeBlobReader owner, byte[] blob, Encoding encoding, Dictionary<string, int> assigned, List<string> unknown)
    {
        private int _pos;
        public readonly List<string> Fixed = [];
        public readonly List<string> Properties = [];
        public readonly List<string> Fields = [];

        public bool Run(IList<TypeSignature> parameterTypes)
        {
            if (!TryU16(out var prolog) || prolog != 0x0001)
                return false;

            foreach (var parameter in parameterTypes)
                if (!FixedArgument(parameter, Fixed))
                    return false;

            if (!TryU16(out var namedCount))
                return false;
            for (var i = 0; i < namedCount; i++)
            {
                if (!TryU8(out var kind) || kind is not (0x53 or 0x54))
                    return false;
                if (!FieldOrPropType(out var type) || !SerString(out _))
                    return false;
                if (!Value(type, kind == 0x54 ? Properties : Fields))
                    return false;
            }
            return _pos == blob.Length;
        }

        private bool FixedArgument(TypeSignature type, List<string>? strings)
        {
            switch (type)
            {
                case SzArrayTypeSignature array:
                    if (!TryU32(out var count))
                        return false;
                    if (count == uint.MaxValue)
                        return true;
                    for (var i = 0u; i < count; i++)
                        if (!FixedArgument(array.BaseType, null))
                            return false;
                    return true;
                case TypeDefOrRefSignature { Type: { } typeRef } when typeRef.Namespace == "System" && typeRef.Name == "Type":
                    return SerString(out _);
                case TypeDefOrRefSignature { IsValueType: true, Type: { } enumType }:
                    return Skip(EnumWidth(SerializedName(enumType)));
            }

            return type.ElementType switch
            {
                ElementType.String => StringArgument(strings),
                ElementType.Object => FieldOrPropType(out var boxed) && Value(boxed, null),
                var element when Width(element) is { } width => Skip(width),
                _ => false,
            };
        }

        // A FieldOrPropType: a primitive code, a string, a type, a boxed object, an enum or an array of those.
        private readonly record struct ArgType(byte Code, string? EnumName = null, ArgType[]? Element = null);

        private bool FieldOrPropType(out ArgType type)
        {
            type = default;
            if (!TryU8(out var code))
                return false;
            switch (code)
            {
                case >= 0x02 and <= 0x0E or 0x50 or 0x51:
                    type = new ArgType(code);
                    return true;
                case 0x55:
                    if (!SerString(out var name) || name is null)
                        return false;
                    type = new ArgType(code, WithoutAssembly(name));
                    return true;
                case 0x1D:
                    if (!FieldOrPropType(out var element))
                        return false;
                    type = new ArgType(code, Element: [element]);
                    return true;
                default:
                    return false;
            }
        }

        private bool Value(ArgType type, List<string>? strings)
        {
            switch (type.Code)
            {
                case 0x0E:
                    return StringArgument(strings);
                case 0x50:
                    return SerString(out _);
                case 0x51:
                    return FieldOrPropType(out var boxed) && Value(boxed, null);
                case 0x55:
                    return Skip(EnumWidth(type.EnumName!));
                case 0x1D:
                    if (!TryU32(out var count))
                        return false;
                    if (count == uint.MaxValue)
                        return true;
                    for (var i = 0u; i < count; i++)
                        if (!Value(type.Element![0], null))
                            return false;
                    return true;
                default:
                    return Width((ElementType) type.Code) is { } width && Skip(width);
            }
        }

        private int EnumWidth(string name)
        {
            if (owner._localEnumWidths.TryGetValue(name, out var local))
                return local;
            if (!assigned.TryGetValue(name, out var width))
            {
                width = EnumWidths[0];
                assigned[name] = width;
                unknown.Add(name);
            }
            return width;
        }

        private bool StringArgument(List<string>? strings)
        {
            if (!SerString(out var text))
                return false;
            if (strings is not null && !string.IsNullOrEmpty(text))
                strings.Add(text);
            return true;
        }

        private bool SerString(out string? text)
        {
            text = null;
            if (_pos < blob.Length && blob[_pos] == 0xFF)
            {
                _pos++;
                return true;
            }
            if (!TryCompressedU32(out var length) || length > blob.Length - _pos)
                return false;
            try
            {
                text = encoding.GetString(blob, _pos, (int) length);
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
            _pos += (int) length;
            return true;
        }

        private bool TryCompressedU32(out uint value)
        {
            value = 0;
            if (_pos >= blob.Length)
                return false;
            var b = blob[_pos];
            if ((b & 0x80) == 0)
            {
                value = b;
                _pos += 1;
                return true;
            }
            if ((b & 0xC0) == 0x80 && _pos + 2 <= blob.Length)
            {
                value = (uint) (((b & 0x3F) << 8) | blob[_pos + 1]);
                _pos += 2;
                return true;
            }
            if ((b & 0xE0) == 0xC0 && _pos + 4 <= blob.Length)
            {
                value = (uint) (((b & 0x1F) << 24) | (blob[_pos + 1] << 16) | (blob[_pos + 2] << 8) | blob[_pos + 3]);
                _pos += 4;
                return true;
            }
            return false;
        }

        private bool TryU8(out byte value)
        {
            value = 0;
            if (_pos + 1 > blob.Length)
                return false;
            value = blob[_pos++];
            return true;
        }

        private bool TryU16(out ushort value)
        {
            value = 0;
            if (_pos + 2 > blob.Length)
                return false;
            value = BinaryPrimitives.ReadUInt16LittleEndian(blob.AsSpan(_pos));
            _pos += 2;
            return true;
        }

        private bool TryU32(out uint value)
        {
            value = 0;
            if (_pos + 4 > blob.Length)
                return false;
            value = BinaryPrimitives.ReadUInt32LittleEndian(blob.AsSpan(_pos));
            _pos += 4;
            return true;
        }

        private bool Skip(int count)
        {
            if (_pos + count > blob.Length)
                return false;
            _pos += count;
            return true;
        }
    }
}
