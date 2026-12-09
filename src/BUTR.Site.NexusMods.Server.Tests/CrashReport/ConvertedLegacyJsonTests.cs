using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;

using Microsoft.Extensions.Logging.Abstractions;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// Since late 2026 the crash reporter serves newer legacy uploads (versions 10 and 12) as JSON converted by the legacy
// HTML parser, and renders their HTML from it in a layout ("Stacktrace:") that the legacy HTML parser reads no frames from.
public sealed class ConvertedLegacyJsonTests
{
    // The v14 fixture as the crash reporter converts a version 10 upload: legacy version, legacy list markup in the stack.
    private static string Converted(byte version) => CrashReportParityTests.Fixture("v14.json")
        .Replace("\"version\": 14,", $"\"version\": {version},")
        .Replace(
            "\"callStack\": \"   at Bannerlord.UIExtenderEx.Prefabs2.PrefabComponent.Patch(XmlDocument document)\\n   at TaleWorlds.GauntletUI.PrefabSystem.WidgetFactory.GetCustomType(String typeName)\",",
            "\"callStack\": \"<ol>\\r\\n   at void TaleWorlds.CampaignSystem.MbEvent<t>.InvokeList(EventHandlerRec<t> list, T t)</t></t></li>\\r\\n   at Bannerlord.UIExtenderEx.Prefabs2.PrefabComponent.Patch(XmlDocument document)</li>\\r\\n\",");

    [Theory]
    [InlineData((byte) 10)]
    [InlineData((byte) 12)]
    public void LegacyVersionJson_ParsesWithItsFrames(byte version)
    {
        var json = Converted(version);
        Assert.Contains("<ol>", json);

        var response = CrashReportParityTests.Read(version, json);

        Assert.Equal(CrashReportParseStatus.Parsed, response.Status);
        var text = response.Report!.ExceptionText.ReplaceLineEndings("\n");
        Assert.Contains("CallStack:\n   at void TaleWorlds.CampaignSystem.MbEvent<t>.InvokeList(EventHandlerRec<t> list, T t)\n   at Bannerlord.UIExtenderEx.Prefabs2.PrefabComponent.Patch(XmlDocument document)\n", text);
        Assert.DoesNotContain("<ol>", text);
        Assert.DoesNotContain("</", text);
        Assert.Equal(version, response.Report.Version);
        Assert.NotEmpty(response.Report.Modules);
    }

    [Theory]
    [InlineData("﻿")]
    [InlineData(" \r\n\t")]
    public void LegacyVersionJson_IsRecognisedAfterBomOrWhitespace(string prefix)
    {
        Assert.Equal(CrashReportParseStatus.Parsed, CrashReportParityTests.Read(10, prefix + Converted(10)).Status);
    }

    [Fact]
    public void LegacyVersionJson_KeysOnItsFrames()
    {
        var response = CrashReportParityTests.Read(10, Converted(10));
        CrashReportParseResults.ToEntity(NullLogger.Instance, response, TenantId.Bannerlord, CrashReportFileId.From("17W7Y6"),
            CrashReportUrl.From("https://report.butr.link/17W7Y6"), Instant.FromUtc(2026, 11, 24, 17, 22), 10, out var entity);

        var search = CrashReportSearchEntity.Create(entity!);

        Assert.Contains("InvokeList", search.Exception);
        // Not the frameless key, which would include the report id.
        Assert.NotEqual(
            Domain.Helpers.CrashReportFingerprint.Compute(search.LastExceptionTypeId, "CallStack:\n", (string) search.Url),
            search.Fingerprint);
    }
}
