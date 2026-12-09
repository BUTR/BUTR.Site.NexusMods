using AsmResolver;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Serialized;
using AsmResolver.PE.DotNet.Cil;
using AsmResolver.PE.DotNet.Metadata;
using AsmResolver.PE.DotNet.Metadata.Tables;

namespace BUTR.Site.NexusMods.WasmTools;

/// <summary>A string found in an assembly and the member that declares it.</summary>
public record StringOwner(string Text, string Owner);

/// <summary>A TaleWorlds localization string split into its <c>{=id}</c> and the text after it.</summary>
public record LocalizationEntry(string Id, string Original);

/// <summary>A literal string field or <c>ldstr</c> operand, addressed by a location unique within its module.</summary>
public sealed record EditableString(string Location, string Text, Action<string> Replace);

/// <summary>Enumerates string constants, <c>ldstr</c> operands and attribute arguments of a managed assembly.</summary>
public static class AssemblyReader
{
    // Uploaded mods arrive without their references, and nothing here needs them resolved.
    public static ModuleDefinition Read(byte[] assembly) =>
        ModuleDefinition.FromBytes(assembly, new ModuleReaderParameters(EmptyErrorListener.Instance), createRuntimeContext: false);

    public static IEnumerable<LocalizationEntry> ParseAssemblyLocalizations(byte[] assembly)
    {
        foreach (var str in ParseAssemblyStrings(assembly))
            if (LocalizationUtils.TryParseTranslationString(str.Text, out var id, out var content))
                yield return new(id, content);
    }

    public static IEnumerable<StringOwner> ParseAssemblyStrings(byte[] assembly)
    {
        var module = Read(assembly);
        var allTypes = GetAllTypes(module).ToList();

        foreach (var field in allTypes.SelectMany(x => x.Fields))
        {
            if (TryGetStringConstant(field, out var text) && !string.IsNullOrEmpty(text))
                yield return new(text, $"{field.DeclaringType!.Name}.{field.Name}");
        }

        foreach (var method in allTypes.SelectMany(x => x.Methods))
        {
            if (method.CilMethodBody is not { } body)
                continue;

            var owner = $"{method.DeclaringType!.Name}.{method.Name}";
            foreach (var instruction in body.Instructions)
            {
                if (instruction.Operand is string text && !string.IsNullOrEmpty(text))
                    yield return new(text, owner);
            }
        }

        var attributes = (module.Assembly?.CustomAttributes ?? [])
            .Concat(module.CustomAttributes)
            .Concat(allTypes.SelectMany(y => y.CustomAttributes))
            .Concat(allTypes.SelectMany(y => y.Fields).SelectMany(y => y.CustomAttributes))
            .Concat(allTypes.SelectMany(y => y.Properties).SelectMany(y => y.CustomAttributes))
            .Concat(allTypes.SelectMany(y => y.Methods).SelectMany(y => y.CustomAttributes))
            .Concat(allTypes.SelectMany(y => y.Events).SelectMany(y => y.CustomAttributes))
            .Concat(allTypes.SelectMany(y => y.Interfaces).SelectMany(y => y.CustomAttributes));
        var blobOf = AttributeBlobs(module);
        var reader = new AttributeBlobReader(module);
        foreach (var customAttribute in attributes)
        {
            if (blobOf(customAttribute) is not { } blob || customAttribute.Constructor?.Signature?.ParameterTypes is not { } parameterTypes)
                continue;

            var owner = customAttribute.Constructor.DeclaringType?.Name ?? string.Empty;
            foreach (var text in reader.ReadStrings(blob, parameterTypes) ?? [])
                yield return new(text, owner);
        }
    }

    /// <summary>
    /// Literal string fields and <c>ldstr</c> operands in metadata order. Overloads share a name, so a location that
    /// repeats gets a <c>#n</c> suffix; repeats only occur among methods with the same <c>Type.Method</c> prefix.
    /// </summary>
    /// <param name="includeMethod">
    /// Limits which <c>Type.Method</c> bodies are read: reading a body makes AsmResolver re-assemble it on write.
    /// </param>
    public static IEnumerable<EditableString> EditableStrings(ModuleDefinition module, Func<string, bool>? includeMethod = null)
    {
        var seen = new Dictionary<string, int>();
        string Unique(string location)
        {
            var n = seen.GetValueOrDefault(location) + 1;
            seen[location] = n;
            return n == 1 ? location : $"{location}#{n}";
        }

        foreach (var type in GetAllTypes(module))
        {
            var typeName = FullName(type);

            foreach (var field in type.Fields)
                if (TryGetStringConstant(field, out var text))
                    yield return new(Unique($"{typeName}.{field.Name}"), text, s => field.Constant = Constant.FromValue(s));

            foreach (var method in type.Methods)
            {
                var prefix = $"{typeName}.{method.Name}";
                if (includeMethod?.Invoke(prefix) == false || method.CilMethodBody is not { } body)
                    continue;

                // A body read here is re-assembled on write: keep its original max stack and handler order.
                body.ComputeMaxStackOnBuild = false;
                body.SortExceptionHandlersOnBuild = false;
                // AsmResolver emits a tiny header whenever IsFat is false, which drops InitLocals (the zeroing of
                // stackalloc memory); a max stack above 8 keeps the fat header. IsFat reflects the original header
                // until the instructions are decoded, so they are decoded first.
                var instructions = body.Instructions;
                if (body.InitializeLocals && !body.IsFat)
                    body.MaxStack = 9;
                foreach (var ins in instructions)
                    if (ins.OpCode.Code == CilCode.Ldstr && ins.Operand is string text)
                        yield return new(Unique($"{prefix}+IL_{ins.Offset:X4}"), text, s => ins.Operand = s);
            }
        }
    }

    // The raw value blob of each attribute, read from the module's own metadata.
    private static Func<CustomAttribute, byte[]?> AttributeBlobs(ModuleDefinition module)
    {
        if (module.DotNetDirectory?.Metadata is not { } metadata
            || !metadata.TryGetStream<BlobStream>(out var blobs)
            || !metadata.TryGetStream<TablesStream>(out var tables))
            return _ => null;

        var rows = tables.GetTable<CustomAttributeRow>(TableIndex.CustomAttribute);
        return attribute => attribute.MetadataToken.Rid is var rid and > 0 && rid <= rows.Count
            ? blobs.GetBlobByIndex(rows[(int) rid - 1].Value)
            : null;
    }

    private static bool TryGetStringConstant(FieldDefinition field, out string text)
    {
        text = string.Empty;
        if (!field.IsLiteral || field.Constant is not { Type: ElementType.String, Value: { } value })
            return false;

        text = value.InterpretData(ElementType.String) as string ?? string.Empty;
        return true;
    }

    // Depth-first, declaring type before its nested types; this order makes the #n location suffixes stable.
    private static IEnumerable<TypeDefinition> GetAllTypes(ModuleDefinition module)
    {
        var stack = new Stack<TypeDefinition>(module.TopLevelTypes.Reverse());
        while (stack.TryPop(out var type))
        {
            yield return type;
            for (var i = type.NestedTypes.Count - 1; i >= 0; i--)
                stack.Push(type.NestedTypes[i]);
        }
    }

    // "Namespace.Name", nested types as "Declaring/Nested" (the location format the editor has always used).
    private static string FullName(TypeDefinition type) => type.DeclaringType is { } declaringType
        ? $"{FullName(declaringType)}/{type.Name}"
        : string.IsNullOrEmpty(type.Namespace) ? type.Name! : $"{type.Namespace}.{type.Name}";
}
