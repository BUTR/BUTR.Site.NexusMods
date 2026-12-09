using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Logging.Abstractions;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportFingerprintTests
{
    private static readonly ExceptionTypeId NullReference = ExceptionTypeId.From("System.NullReferenceException");

    [Theory]
    // v14 JSON: return type and a Harmony patch suffix.
    [InlineData(
        "at void TaleWorlds.CampaignSystem.Conversation.ConversationManager.ProcessSentence_Patch1(ConversationManager this, ConversationSentenceOption o)",
        "TaleWorlds.CampaignSystem.Conversation.ConversationManager.ProcessSentence")]
    // Legacy HTML: generic arguments parsed as tags.
    [InlineData(
        "at void TaleWorlds.CampaignSystem.MbEvent<t>.InvokeList(EventHandlerRec<t> list, T t)</t></t></li>",
        "TaleWorlds.CampaignSystem.MbEvent.InvokeList")]
    // Oldest format: no return type.
    [InlineData(
        "at TaleWorlds.Core.ItemRosterElement.set_Amount(Int32 value)</li>",
        "TaleWorlds.Core.ItemRosterElement.set_Amount")]
    // v13 JSON: file and line suffix.
    [InlineData(
        "at void MissionDuel.missionLogics.DuelMissionLogic.OnAgentRemoved(Agent a, Agent b) in E:/code/mod/DuelMissionLogic.cs:line 75",
        "MissionDuel.missionLogics.DuelMissionLogic.OnAgentRemoved")]
    [InlineData(
        "at System.Collections.Generic.Dictionary<System.String, System.Collections.Generic.List<int>>.TryInsert(TKey key)",
        "System.Collections.Generic.Dictionary.TryInsert")]
    [InlineData(
        "at MCM.UI.GUI.ViewModels.ModOptionsVM.&lt;.ctor&gt;b__1(Object _)</li>",
        "MCM.UI.GUI.ViewModels.ModOptionsVM.b__1")]
    [InlineData(
        "at void MCM.UI.GUI.ViewModels.ModOptionsVM.<.ctor>b__1(object _)",
        "MCM.UI.GUI.ViewModels.ModOptionsVM.b__1")]
    [InlineData("at Ns.Type.Method_Patch", "Ns.Type.Method_Patch")]
    [InlineData("at Ns.Type.Method_Patch12", "Ns.Type.Method")]
    public void NormaliseFrame_ReducesToBareMethodName(string line, string expected)
    {
        Assert.Equal(expected, CrashReportFingerprint.NormaliseFrame(line));
    }

    [Fact]
    public void InnermostFrames_TakesTheLastExceptionInTheChain()
    {
        var text = """

Exception information
Type: System.InvalidOperationException
Message: outer
CallStack:
   at Outer.Wrapper.Rethrow()

Inner Exception information
Type: System.NullReferenceException
Message: inner
CallStack:
   at Inner.Thrower.Throw()
   at Inner.Caller.Call()

""";

        Assert.Equal(new[] { "Inner.Thrower.Throw", "Inner.Caller.Call" }, CrashReportFingerprint.InnermostFrames(text));
    }

    [Fact]
    public void InnermostFrames_WithoutInnerException_TakesTheWholeText()
    {
        var text = "Exception information\nCallStack:\n   at A.B.C()\n   not a frame\n   at D.E.F()\n";

        Assert.Equal(new[] { "A.B.C", "D.E.F" }, CrashReportFingerprint.InnermostFrames(text));
    }

    [Fact]
    public void Compute_KeepsOnlyTheFirstFiveFrames()
    {
        var five = "CallStack:\n" + string.Join("\n", Enumerable.Range(0, 5).Select(i => $"at A.B.M{i}()"));

        Assert.Equal(
            CrashReportFingerprint.Compute(NullReference, five),
            CrashReportFingerprint.Compute(NullReference, five + "\nat A.B.Extra()"));
    }

    [Fact]
    public void Compute_MatchesTheSameCrashAcrossFormats()
    {
        var json = """
Exception information
CallStack:
   at void TaleWorlds.CampaignSystem.MbEvent<T>.InvokeList(EventHandlerRec<T> list, T t) in D:/src/MbEvent.cs:line 40
   at void TaleWorlds.Core.ItemRosterElement.set_Amount_Patch2(int value)
""";
        var legacy = """
Exception information
CallStack:
<ol>
at TaleWorlds.CampaignSystem.MbEvent<t>.InvokeList(EventHandlerRec<t> list, T t)</t></t></li>
at TaleWorlds.Core.ItemRosterElement.set_Amount(Int32 value)</li>
""";

        Assert.Equal(CrashReportFingerprint.Compute(NullReference, json), CrashReportFingerprint.Compute(NullReference, legacy));
    }

    [Fact]
    public void Compute_SeparatesExceptionTypes()
    {
        var text = "at A.B.C()";

        Assert.NotEqual(
            CrashReportFingerprint.Compute(NullReference, text),
            CrashReportFingerprint.Compute(ExceptionTypeId.From("System.InvalidOperationException"), text));
    }

    public static IEnumerable<object[]> Fixtures()
    {
        yield return new object[] { (byte) 12, "v12.html", "System.IO.FileNotFoundException", new[] { "System.Reflection.RuntimeAssembly.GetType" } };
        yield return new object[] { (byte) 13, "v13.json", "System.TypeLoadException", new[] { "System.RuntimeTypeHandle.GetTypeByName" } };
        yield return new object[] { (byte) 14, "v14.json", "System.NullReferenceException", new[] { "HarmonyLib.PatchProcessor.Patch" } };
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void SearchEntity_KeysOnTheInnermostException(byte version, string fixture, string exceptionType, string[] frames)
    {
        var response = CrashReportParityTests.Read(version, CrashReportParityTests.Fixture(fixture));
        CrashReportParseResults.ToEntity(NullLogger.Instance, response, TenantId.Bannerlord, CrashReportFileId.From("FIXTURE0001"),
            CrashReportUrl.From("https://crash.example/FIXTURE0001"), Instant.FromUtc(2026, 12, 1, 10, 30), version, out var entity);
        Assert.NotNull(entity);

        var search = CrashReportSearchEntity.Create(entity!);

        Assert.Equal(exceptionType, (string) search.LastExceptionTypeId);
        Assert.Equal(frames, CrashReportFingerprint.InnermostFrames(search.Exception));
        Assert.Equal(CrashReportFingerprint.Compute(search.LastExceptionTypeId, search.Exception), search.Fingerprint);
    }
}
