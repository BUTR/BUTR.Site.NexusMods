using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;

using AsmResolver.PE.DotNet.Metadata.Tables;

using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class ModuleManifestParserTests
{
    private static ModuleManifestParseResult Parse(IModuleManifestParser parser, byte[] data)
    {
        using var stream = new MemoryStream(data);
        return parser.Parse(stream);
    }

    // -------- Shared file-name matching --------

    [Theory]
    [InlineData("SubModule.xml", true)]
    [InlineData("Modules/Foo/SubModule.xml", true)]
    [InlineData("Modules\\Foo\\SubModule.xml", true)]
    [InlineData("submodule.xml", true)]
    [InlineData("NotSubModule.xml", false)]
    [InlineData("SubModule.xml.bak", false)]
    public void Bannerlord_IsManifestFile_MatchesByFileNameAcrossSeparators(string path, bool expected)
    {
        Assert.Equal(expected, new BannerlordModuleManifestParser().IsManifestFile(path));
    }

    [Theory]
    [InlineData("mod.dll", true)]
    [InlineData("plugins/Some.Mod.dll", true)]
    [InlineData("plugins\\Some.Mod.DLL", true)]
    [InlineData("readme.txt", false)]
    public void BepInEx_IsManifestFile_MatchesDllExtension(string path, bool expected)
    {
        Assert.Equal(expected, new BepInExModuleManifestParser().IsManifestFile(path));
    }

    [Theory]
    [InlineData("Mod.tmod", true)]
    [InlineData("nested/Mod.tmod", true)]
    [InlineData("Mod.zip", false)]
    public void Terraria_IsManifestFile_MatchesTmodExtension(string path, bool expected)
    {
        Assert.Equal(expected, new TerrariaModuleManifestParser().IsManifestFile(path));
    }

    [Theory]
    [InlineData("manifest.json", true)]
    [InlineData("Content Pack/manifest.json", true)]
    [InlineData("manifest.json5", false)]
    public void StardewValley_IsManifestFile_MatchesManifestJson(string path, bool expected)
    {
        Assert.Equal(expected, new StardewValleyModuleManifestParser().IsManifestFile(path));
    }

    [Theory]
    [InlineData("About.xml", true)]
    [InlineData("About/About.xml", true)]
    [InlineData("About\\About.xml", true)]
    [InlineData("about.xml", true)]
    [InlineData("NotAbout.xml", false)]
    [InlineData("About.xml.bak", false)]
    public void Rimworld_IsManifestFile_MatchesAboutXml(string path, bool expected)
    {
        Assert.Equal(expected, new RimworldModuleManifestParser().IsManifestFile(path));
    }

    // -------- Bannerlord --------

    [Fact]
    public void Bannerlord_Parse_MalformedXml_IsFailure()
    {
        var result = Parse(new BannerlordModuleManifestParser(), Encoding.UTF8.GetBytes("<Module><broken"));
        Assert.True(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Theory]
    [InlineData("v1.2")]
    [InlineData("1.2.3")]
    [InlineData("")]
    public void Bannerlord_Parse_MalformedVersion_IsFailure_NotAnEmptyVersionRelease(string version)
    {
        // ModuleInfoExtended.FromXml ignores TryParse's result and yields ApplicationVersion.Empty; that must not
        // become a release.
        var xml = $"""
            <Module>
              <Id value="TestModule" />
              <Name value="Test Module" />
              <Version value="{version}" />
              <SingleplayerModule value="true" />
              <MultiplayerModule value="false" />
              <DependedModules />
              <SubModules />
            </Module>
            """;
        var result = Parse(new BannerlordModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.True(result.IsFailure);
        Assert.Contains($"malformed Version '{version}'", result.Exception!.Message);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void Bannerlord_Parse_ValidSubModule_Succeeds()
    {
        const string xml = """
            <Module>
              <Id value="TestModule" />
              <Name value="Test Module" />
              <Version value="v1.2.3" />
              <Official value="false" />
              <SingleplayerModule value="true" />
              <MultiplayerModule value="false" />
              <DependedModules />
              <SubModules />
            </Module>
            """;
        var result = Parse(new BannerlordModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("TestModule", manifest.ModuleId.Value);
    }

    // -------- Terraria .tmod --------

    private static byte[] BuildTmod(string tModLoaderVersion, string name, string version, bool legacyDeflate = false)
    {
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("TMOD"));
            writer.Write(tModLoaderVersion);
            writer.Write(new byte[20]);   // hash
            writer.Write(new byte[256]);  // signature
            writer.Write(0);              // data length
            if (!legacyDeflate)
            {
                writer.Write(name);
                writer.Write(version);
            }
        }

        if (legacyDeflate)
        {
            using var deflate = new DeflateStream(ms, CompressionMode.Compress, leaveOpen: true);
            using var dw = new BinaryWriter(deflate, Encoding.UTF8, leaveOpen: true);
            dw.Write(name);
            dw.Write(version);
        }

        return ms.ToArray();
    }

    [Fact]
    public void Terraria_Parse_ModernHeader_Succeeds()
    {
        var result = Parse(new TerrariaModuleManifestParser(), BuildTmod("2022.9", "MyTerrariaMod", "1.2.3"));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("MyTerrariaMod", manifest.ModuleId.Value);
        Assert.Equal("1.2.3", manifest.Version.Value);
    }

    [Fact]
    public void Terraria_Parse_LegacyDeflateHeader_Succeeds()
    {
        var result = Parse(new TerrariaModuleManifestParser(), BuildTmod("0.10.1.5", "LegacyMod", "0.5.0", legacyDeflate: true));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("LegacyMod", manifest.ModuleId.Value);
        Assert.Equal("0.5.0", manifest.Version.Value);
    }

    [Fact]
    public void Terraria_Parse_WrongMagic_IsFailure()
    {
        var result = Parse(new TerrariaModuleManifestParser(), Encoding.ASCII.GetBytes("XXXXnotatmod"));
        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Terraria_Parse_OversizedLoaderVersion_FailsWithoutReadingIt()
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("TMOD"));
        ms.Write(new byte[] { 0xFF, 0xFF, 0xFF, 0x7F }); // 7-bit length prefix of ~268 MB
        ms.Write(new byte[1024]);

        var result = Parse(new TerrariaModuleManifestParser(), ms.ToArray());

        Assert.True(result.IsFailure);
        Assert.IsType<InvalidDataException>(result.Exception);
    }

    [Fact]
    public void Terraria_Parse_Truncated_IsFailure()
    {
        var result = Parse(new TerrariaModuleManifestParser(), Encoding.ASCII.GetBytes("TMOD"));
        Assert.True(result.IsFailure);
    }

    // -------- BepInEx (Valheim) --------

    internal static byte[] BuildAssembly(params (string Guid, string Name, string Version)[] plugins)
    {
        var module = new ModuleDefinition("TestPlugin.dll", KnownCorLibs.SystemRuntime_v9_0_0_0);
        var factory = module.CorLibTypeFactory;

        var bepInEx = new AssemblyReference("BepInEx", new Version(5, 4, 0, 0));
        module.AssemblyReferences.Add(bepInEx);
        var attributeType = new TypeReference(module, bepInEx, "BepInEx", "BepInPlugin");
        var ctorSignature = MethodSignature.CreateInstance(factory.Void, new TypeSignature[] { factory.String, factory.String, factory.String });
        var ctor = new MemberReference(attributeType, ".ctor", ctorSignature);

        var index = 0;
        foreach (var (guid, name, version) in plugins)
        {
            var type = new TypeDefinition("TestNamespace", $"TestPlugin{index++}", TypeAttributes.Public | TypeAttributes.Class, factory.Object.ToTypeDefOrRef());
            type.CustomAttributes.Add(new CustomAttribute(ctor, new CustomAttributeSignature(new[]
            {
                new CustomAttributeArgument(factory.String, guid),
                new CustomAttributeArgument(factory.String, name),
                new CustomAttributeArgument(factory.String, version),
            })));
            module.TopLevelTypes.Add(type);
        }

        using var ms = new MemoryStream();
        module.Write(ms);
        return ms.ToArray();
    }

    [Fact]
    public void BepInEx_Parse_PluginAttribute_YieldsGuidAsModuleId()
    {
        var result = Parse(new BepInExModuleManifestParser(), BuildAssembly(("com.jotunn.jotunn", "Jotunn", "2.4.0")));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("com.jotunn.jotunn", manifest.ModuleId.Value);
        Assert.Equal("2.4.0", manifest.Version.Value);
        Assert.Equal("Jotunn", manifest.GenericManifest.Name);
    }

    [Fact]
    public void BepInEx_Parse_MultiplePlugins_YieldsAll()
    {
        var result = Parse(new BepInExModuleManifestParser(), BuildAssembly(("com.a.mod", "A", "1.0.0"), ("com.b.mod", "B", "2.0.0")));

        Assert.False(result.IsFailure);
        Assert.Equal(2, result.Manifests.Count);
        Assert.Contains(result.Manifests, x => x.ModuleId.Value == "com.a.mod");
        Assert.Contains(result.Manifests, x => x.ModuleId.Value == "com.b.mod");
    }

    [Fact]
    public void BepInEx_Parse_AssemblyWithoutPlugin_IsNotAManifest()
    {
        var result = Parse(new BepInExModuleManifestParser(), BuildAssembly());
        Assert.False(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void BepInEx_Parse_NativeOrNonManagedDll_IsNotAManifest()
    {
        // A non-.NET DLL (e.g. a native dependency) is a benign non-manifest, not a failure.
        var result = Parse(new BepInExModuleManifestParser(), "MZ this is not a managed assembly"u8.ToArray());
        Assert.False(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    // -------- Stardew Valley (SMAPI) --------

    [Fact]
    public void StardewValley_Parse_Manifest_YieldsUniqueIdAsModuleId()
    {
        const string json = """
            {
              "Name": "Lookup Anything",
              "Author": "Pathoschild",
              "Version": "1.2.3",
              "Description": "See mod info in game.",
              "UniqueID": "Pathoschild.LookupAnything",
              "EntryDll": "LookupAnything.dll"
            }
            """;
        var result = Parse(new StardewValleyModuleManifestParser(), Encoding.UTF8.GetBytes(json));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("Pathoschild.LookupAnything", manifest.ModuleId.Value);
        Assert.Equal("1.2.3", manifest.Version.Value);
        Assert.Equal("Lookup Anything", manifest.GenericManifest.Name);
    }

    [Fact]
    public void StardewValley_Parse_LegacyObjectVersion_IsNormalised()
    {
        const string json = """
            {
              "UniqueID": "Some.Mod",
              "Version": { "MajorVersion": 1, "MinorVersion": 2, "PatchVersion": 3 }
            }
            """;
        var result = Parse(new StardewValleyModuleManifestParser(), Encoding.UTF8.GetBytes(json));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("1.2.3", manifest.Version.Value);
    }

    [Fact]
    public void StardewValley_Parse_CommentsTrailingCommasAndLowercaseKeys_AreAccepted()
    {
        const string json = """
            {
              // SMAPI reads manifests leniently
              "uniqueID": "Some.Mod",
              "name": "Some Mod",
              "version": { "MajorVersion": 1, "MinorVersion": 2, "PatchVersion": 3, "Build": "beta" },
              "updateKeys": [ "Nexus:1", ],
            }
            """;
        var result = Parse(new StardewValleyModuleManifestParser(), Encoding.UTF8.GetBytes(json));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("Some.Mod", manifest.ModuleId.Value);
        Assert.Equal("1.2.3-beta", manifest.Version.Value);
        Assert.Equal("Some Mod", manifest.GenericManifest.Name);
        Assert.Equal("Nexus:1", manifest.FullManifest.RootElement.GetProperty("UpdateKeys")[0].GetString());
    }

    [Fact]
    public void StardewValley_Parse_ManifestWithoutUniqueId_IsNotAManifest()
    {
        // e.g. a Thunderstore manifest.json that shares the file name but isn't a SMAPI mod.
        var result = Parse(new StardewValleyModuleManifestParser(), Encoding.UTF8.GetBytes("""{ "name": "x", "version_number": "1.0.0" }"""));
        Assert.False(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void StardewValley_Parse_MalformedJson_IsFailure()
    {
        var result = Parse(new StardewValleyModuleManifestParser(), Encoding.UTF8.GetBytes("{ not valid json "));
        Assert.True(result.IsFailure);
    }

    // -------- RimWorld (About.xml) --------

    [Fact]
    public void Rimworld_Parse_ValidAbout_YieldsLowercasedPackageIdAsModuleId()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <ModMetaData>
              <packageId>Brrainz.Harmony</packageId>
              <name>Harmony</name>
              <author>Andreas Pardeike</author>
              <url>https://github.com/pardeike/HarmonyRimWorld</url>
              <description>Harmony library for RimWorld.</description>
              <supportedVersions>
                <li>1.4</li>
                <li>1.5</li>
              </supportedVersions>
            </ModMetaData>
            """;
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        // RimWorld compares packageIds case-insensitively, so the canonical id is lower-cased.
        Assert.Equal("brrainz.harmony", manifest.ModuleId.Value);
        Assert.Equal("Harmony", manifest.GenericManifest.Name);
        Assert.Equal("https://github.com/pardeike/HarmonyRimWorld", manifest.GenericManifest.Url);
        Assert.True(manifest.GenericManifest.IsSingleplayer);
        Assert.False(manifest.GenericManifest.IsMultiplayer);
    }

    [Fact]
    public void Rimworld_Parse_NoModVersion_DefaultsVersion()
    {
        const string xml = """
            <ModMetaData>
              <packageId>author.mod</packageId>
              <name>Mod</name>
            </ModMetaData>
            """;
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("0.0.0", manifest.Version.Value);
    }

    [Fact]
    public void Rimworld_Parse_MissingPackageId_FallsBackToName()
    {
        // Pre-1.1 mods predate packageId; the display name becomes the id.
        const string xml = """
            <ModMetaData>
              <name>Legacy Mod</name>
            </ModMetaData>
            """;
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("Legacy Mod", manifest.ModuleId.Value);
    }

    [Fact]
    public void Rimworld_Parse_NonModMetaDataRoot_IsNotAManifest()
    {
        // An About.xml that isn't a RimWorld manifest (shares the file name only).
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes("<SomethingElse><x>1</x></SomethingElse>"));
        Assert.False(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void Rimworld_Parse_MalformedXml_IsFailure()
    {
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes("<ModMetaData><broken"));
        Assert.True(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void Rimworld_Parse_UnescapedAmpersandInText_IsSanitisedAndSucceeds()
    {
        // RimWorld tolerates raw '&' in About.xml (e.g. "Kite & Fight"); System.Xml would otherwise fail
        // with "parsing EntityName". Stray ampersands are escaped, while existing entities are left intact.
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <ModMetaData>
              <packageId>author.kiteandfight</packageId>
              <name>Kite & Fight</name>
              <description>R&D options &amp; more; see A&B.</description>
            </ModMetaData>
            """;
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("author.kiteandfight", manifest.ModuleId.Value);
        Assert.Equal("Kite & Fight", manifest.GenericManifest.Name);
        // The pre-existing &amp; decodes to a single '&' (not double-escaped).
        Assert.Equal("R&D options & more; see A&B.", manifest.FullManifest.RootElement.GetProperty("Description").GetString());
    }

    [Fact]
    public void Rimworld_Parse_FullManifest_CapturesEntireAboutXmlIntoModel()
    {
        // Everything About.xml can carry (list nodes, nested dependency objects, version-specific blocks, unmodelled
        // elements) must survive into the typed full manifest.
        const string xml = """
            <ModMetaData>
              <packageId>Author.Mod</packageId>
              <name>Mod</name>
              <authors>
                <li>Alice</li>
                <li>Bob</li>
              </authors>
              <supportedVersions>
                <li>1.5</li>
                <li>1.6</li>
              </supportedVersions>
              <modDependencies>
                <li>
                  <packageId>brrainz.harmony</packageId>
                  <displayName>Harmony</displayName>
                  <alternativePackageIds IgnoreIfNoMatchingField="True">
                    <li>brrainz.harmony.dev</li>
                  </alternativePackageIds>
                </li>
              </modDependencies>
              <modDependenciesByVersion>
                <v1.6>
                  <li>
                    <packageId>erdelf.HumanoidAlienRaces</packageId>
                  </li>
                </v1.6>
              </modDependenciesByVersion>
              <loadAfter>
                <li>erdelf.HumanoidAlienRaces</li>
              </loadAfter>
              <forceLoadAfter>
                <li>brrainz.harmony</li>
              </forceLoadAfter>
              <customModManagerField>keep me</customModManagerField>
            </ModMetaData>
            """;
        var result = Parse(new RimworldModuleManifestParser(), Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsFailure);
        var manifest = Assert.Single(result.Manifests);
        var root = manifest.FullManifest.RootElement;

        // The model preserves the original packageId casing; only the generic id is lower-cased.
        Assert.Equal("Author.Mod", root.GetProperty("PackageId").GetString());
        Assert.Equal("author.mod", manifest.ModuleId.Value);

        // List nodes become arrays.
        Assert.Equal(new[] { "Alice", "Bob" }, root.GetProperty("Authors").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(new[] { "1.5", "1.6" }, root.GetProperty("SupportedVersions").EnumerateArray().Select(x => x.GetString()).ToArray());

        // Nested dependency objects, including 1.6+ alternativePackageIds.
        var dep = root.GetProperty("ModDependencies")[0];
        Assert.Equal("brrainz.harmony", dep.GetProperty("PackageId").GetString());
        Assert.Equal("Harmony", dep.GetProperty("DisplayName").GetString());
        Assert.Equal("brrainz.harmony.dev", dep.GetProperty("AlternativePackageIds")[0].GetString());

        // Version-specific blocks kept as a dictionary keyed by version (the <v> prefix stripped).
        var byVersionDep = root.GetProperty("ModDependenciesByVersion").GetProperty("1.6")[0];
        Assert.Equal("erdelf.HumanoidAlienRaces", byVersionDep.GetProperty("PackageId").GetString());

        // loadAfter and forceLoadAfter stay distinct.
        Assert.Equal("erdelf.HumanoidAlienRaces", root.GetProperty("LoadAfter")[0].GetString());
        Assert.Equal("brrainz.harmony", root.GetProperty("ForceLoadAfter")[0].GetString());

        // An element not modelled explicitly still survives under AdditionalData.
        Assert.Equal("keep me", root.GetProperty("AdditionalData").GetProperty("customModManagerField").GetString());
    }
}