using AsmResolver.DotNet;
using AsmResolver.DotNet.Builder;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Metadata;
using AsmResolver.PE.DotNet.Metadata.Tables;

namespace BUTR.Site.NexusMods.WasmTools;

/// <summary>Re-emits a module read by <see cref="AssemblyReader"/> while copying what it did not change byte for byte.</summary>
public static class AssemblyWriter
{
    public static byte[] Write(ModuleDefinition module)
    {
        PreservePermissionSets(module);

        // The #US heap is kept as-is: AsmResolver decodes strings with unpaired surrogates lossily, so rebuilding
        // the heap would alter them even in methods that were not edited.
        var builder = new ManagedPEImageBuilder(new DotNetDirectoryFactory { MetadataBuilderFlags = MetadataBuilderFlags.PreserveUserStringIndices });
        using var output = new MemoryStream();
        module.Write(output, builder);
        return output.ToArray();
    }

    // Re-encoding a permission set needs the enum types of its arguments resolved, which fails without the
    // uploaded mod's references (e.g. SecurityPermissionFlag in .NET Framework assemblies), so the original
    // blobs are written back instead.
    private static void PreservePermissionSets(ModuleDefinition module)
    {
        if (module.DotNetDirectory?.Metadata is not { } metadata
            || !metadata.TryGetStream<BlobStream>(out var blobs)
            || !metadata.TryGetStream<TablesStream>(out var tables))
            return;

        var rows = tables.GetTable<SecurityDeclarationRow>(TableIndex.DeclSecurity);
        var owners = new List<IHasSecurityDeclaration>();
        if (module.Assembly is { } assembly)
            owners.Add(assembly);
        foreach (var type in module.GetAllTypes())
        {
            owners.Add(type);
            owners.AddRange(type.Methods);
        }

        foreach (var declaration in owners.Where(o => o.HasSecurityDeclarations).SelectMany(o => o.SecurityDeclarations))
        {
            var rid = declaration.MetadataToken.Rid;
            if (rid > 0 && rid <= rows.Count && blobs.GetBlobByIndex(rows[(int) rid - 1].PermissionSet) is { } raw)
                declaration.PermissionSet = new RawPermissionSetSignature(raw);
        }
    }

    private sealed class RawPermissionSetSignature(byte[] raw) : PermissionSetSignature
    {
        protected override void WriteContents(in BlobSerializationContext context) => context.Writer.WriteBytes(raw);
    }
}
