using BUTR.Site.NexusMods.Domain.Primitives;

using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal sealed record TerrariaTmodManifest
{
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string TModLoaderVersion { get; init; }
    public required string? DisplayName { get; init; }
    public required string? Author { get; init; }
    public required string? Homepage { get; init; }
    public required string? Description { get; init; }
    public required string[] ModReferences { get; init; }
    public required string? Side { get; init; }
}

internal sealed class TerrariaModuleManifestParser : IModuleManifestParser
{
    private static readonly Version FirstUncompressedVersion = new(0, 11);

    private const int MaxHeaderStringSize = 4096;
    private const int MaxInfoSize = 1024 * 1024;
    // A .tmod bundles every asset of the mod, but only the header, the file table and the Info entry are read, front
    // to back. Info is normally the first entry; one found only past this many bytes is not looked for.
    internal const int MaxBytesRead = 4 * 1024 * 1024;

    public bool IsManifestFile(string filePathOrName) => ManifestFilePath.FileNameHasExtension(filePathOrName, ".tmod");

    public ManifestEntryLimits EntryLimits => ManifestEntryLimits.SelfBounded;

    public ModuleManifestParseResult Parse(Stream stream)
    {
        try
        {
            using var reader = new BinaryReader(new LengthLimitedStream(stream, MaxBytesRead, leaveOpen: true), Encoding.UTF8, leaveOpen: false);

            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "TMOD")
                return ModuleManifestParseResult.Failed(new InvalidOperationException("Not a .tmod file (magic header != \"TMOD\")."));

            var tModLoaderVersion = ReadShortString(reader);
            reader.ReadBytes(20);   // hash
            reader.ReadBytes(256);  // signature
            reader.ReadInt32();     // data length

            string name;
            string version;
            TmodInfo? info = null;
            if (Version.TryParse(tModLoaderVersion, out var parsedTml) && parsedTml < FirstUncompressedVersion)
            {
                // Legacy pre-0.11 layout: the mod info lives inside a raw-DEFLATE payload (name + version only).
                using var deflate = new DeflateStream(reader.BaseStream, CompressionMode.Decompress, leaveOpen: true);
                using var legacyReader = new BinaryReader(deflate, Encoding.UTF8, leaveOpen: true);
                name = ReadShortString(legacyReader);
                version = ReadShortString(legacyReader);
            }
            else
            {
                name = ReadShortString(reader);
                version = ReadShortString(reader);
                // Best-effort: the richer BuildProperties live in the "Info" archive entry.
                info = TryReadInfo(reader);
            }

            if (string.IsNullOrEmpty(name))
                return ModuleManifestParseResult.Failed(new InvalidOperationException(".tmod header had an empty mod name."));

            var moduleId = ModuleId.From(name);
            var moduleVersion = ModuleVersion.From(string.IsNullOrEmpty(version) ? "0.0.0" : version);
            var displayName = string.IsNullOrEmpty(info?.DisplayName) ? name : info.DisplayName;
            var homepage = string.IsNullOrEmpty(info?.Homepage) ? null : info.Homepage;

            var manifest = ParsedModuleManifest.Create(
                moduleId, moduleVersion, displayName,
                // ModSide.Server (2) means server-only; everything else is playable by a client.
                isSingleplayer: true, isMultiplayer: true, url: homepage,
                JsonSerializer.SerializeToDocument(new TerrariaTmodManifest
                {
                    Name = name,
                    Version = version,
                    TModLoaderVersion = tModLoaderVersion,
                    DisplayName = info?.DisplayName,
                    Author = info?.Author,
                    Homepage = info?.Homepage,
                    Description = info?.Description,
                    ModReferences = info?.ModReferences ?? [],
                    Side = info?.Side,
                }, ManifestSerializerContext.Default.TerrariaTmodManifest));
            return ModuleManifestParseResult.Success([manifest]);
        }
        catch (Exception e)
        {
            return ModuleManifestParseResult.Failed(e);
        }
    }

    private static TmodInfo? TryReadInfo(BinaryReader reader)
    {
        try
        {
            var fileCount = reader.ReadInt32();
            if (fileCount is <= 0 or > 10_000)
                return null;

            var entries = new (string Name, int Length, int CompressedLength)[fileCount];
            for (var i = 0; i < fileCount; i++)
                entries[i] = (ReadShortString(reader), reader.ReadInt32(), reader.ReadInt32());

            // Blobs follow the table contiguously in entry order; read them in order, keeping "Info".
            foreach (var (entryName, length, compressedLength) in entries)
            {
                if (length < 0 || compressedLength < 0)
                    return null;

                if (entryName != "Info")
                {
                    Skip(reader.BaseStream, compressedLength);
                    continue;
                }

                // Lengths come from the upload: checked before they size an allocation.
                if (length > MaxInfoSize || compressedLength > MaxInfoSize)
                    return null;

                var blob = reader.ReadBytes(compressedLength);

                var bytes = length != compressedLength ? Inflate(blob, length) : blob;
                return ParseBuildProperties(bytes);
            }
        }
        catch
        {
            // Best-effort; the core manifest (id/version) is already established.
        }
        return null;
    }

    private static string ReadShortString(BinaryReader reader)
    {
        var length = reader.Read7BitEncodedInt();
        if (length is < 0 or > MaxHeaderStringSize)
            throw new InvalidDataException($".tmod string of {length} bytes is over the {MaxHeaderStringSize} byte limit.");
        return Encoding.UTF8.GetString(reader.ReadBytes(length));
    }

    private static void Skip(Stream stream, int count)
    {
        if (stream.CanSeek)
        {
            stream.Seek(count, SeekOrigin.Current);
            return;
        }

        Span<byte> buffer = stackalloc byte[4096];
        while (count > 0)
        {
            var read = stream.Read(buffer[..Math.Min(buffer.Length, count)]);
            if (read == 0)
                throw new EndOfStreamException();
            count -= read;
        }
    }

    private static byte[] Inflate(byte[] compressed, int uncompressedLength)
    {
        using var source = new MemoryStream(compressed);
        using var deflate = new DeflateStream(source, CompressionMode.Decompress);
        var buffer = new byte[uncompressedLength];
        var read = 0;
        while (read < uncompressedLength)
        {
            var n = deflate.Read(buffer, read, uncompressedLength - read);
            if (n == 0) break;
            read += n;
        }
        return buffer;
    }

    // BuildProperties.ToBytes layout: a flat sequence of string tags until an empty-string terminator; each
    // known tag is followed by its typed value (see tModLoader Terraria.ModLoader.Core/BuildProperties.cs).
    private static TmodInfo ParseBuildProperties(byte[] infoBytes)
    {
        using var ms = new MemoryStream(infoBytes);
        using var reader = new BinaryReader(ms, Encoding.UTF8);

        string? author = null, versionTag = null, displayName = null, homepage = null, description = null, side = null;
        var modReferences = new List<string>();

        for (var tag = reader.ReadString(); tag.Length > 0; tag = reader.ReadString())
        {
            switch (tag)
            {
                case "modReferences": modReferences.AddRange(ReadList(reader)); break;
                case "dllReferences": ReadList(reader); break;
                case "weakReferences": ReadList(reader); break;
                case "sortAfter": ReadList(reader); break;
                case "sortBefore": ReadList(reader); break;
                case "author": author = reader.ReadString(); break;
                case "version": versionTag = reader.ReadString(); break;
                case "displayName": displayName = reader.ReadString(); break;
                case "homepage": homepage = reader.ReadString(); break;
                case "description": description = reader.ReadString(); break;
                case "eacPath": reader.ReadString(); break;
                case "buildVersion": reader.ReadString(); break;
                case "side": side = SideName(reader.ReadByte()); break;
                // Remaining tags (!hideCode, !hideResources, noCompile, includeSource, includePDB, beta) are flags.
                default: break;
            }
        }

        return new TmodInfo(displayName, author, homepage, description, modReferences.ToArray(), side, versionTag);
    }

    // Strings until an empty-string terminator.
    private static List<string> ReadList(BinaryReader reader)
    {
        var list = new List<string>();
        for (var item = reader.ReadString(); item.Length > 0; item = reader.ReadString())
            list.Add(item);
        return list;
    }

    // tModLoader ModSide enum.
    private static string SideName(byte side) => side switch
    {
        0 => "Both",
        1 => "Client",
        2 => "Server",
        3 => "NoSync",
        _ => side.ToString(),
    };

    private sealed record TmodInfo(
        string? DisplayName, string? Author, string? Homepage, string? Description, string[] ModReferences, string? Side, string? Version);
}