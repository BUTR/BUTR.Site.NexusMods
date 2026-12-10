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
    private const string Url = "https://report.butr.link/2A3B4C5D";
    private const string OtherUrl = "https://report.butr.link/9F8E7D6C";

    private const string HarmonyFailure = """

Exception information
Type: HarmonyLib.HarmonyException
Message: Patching exception in method null
CallStack:
   at void HarmonyLib.PatchClassProcessor.ReportException(Exception exception, MethodBase original)
   at List<MethodInfo> HarmonyLib.PatchClassProcessor.Patch()
   at void HarmonyLib.Harmony.PatchAll(Assembly assembly)
   at void GovernorsHandleIssues.SubModule.OnBeforeInitialModuleScreenSetAsRoot()
   at void TaleWorlds.MountAndBlade.Module.OnApplicationTick(float dt)

Inner Exception information
Type: System.NullReferenceException
Message: Object reference not set to an instance of an object.
CallStack:
   at void HarmonyLib.PatchClassProcessor.PatchWithAttributes(ref MethodBase lastOriginal)
   at List<MethodInfo> HarmonyLib.PatchClassProcessor.Patch()

""";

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
    // Compiler-generated names keep their bracketed part and kind letter, not the build-specific ordinal.
    [InlineData(
        "at MCM.UI.GUI.ViewModels.ModOptionsVM.&lt;.ctor&gt;b__1(Object _)</li>",
        "MCM.UI.GUI.ViewModels.ModOptionsVM.<.ctor>b")]
    [InlineData(
        "at void MCM.UI.GUI.ViewModels.ModOptionsVM.<.ctor>b__1(object _)",
        "MCM.UI.GUI.ViewModels.ModOptionsVM.<.ctor>b")]
    [InlineData(
        "at void Ns.Type+<>c__DisplayClass12_0.<OnTick>b__0(Agent a)",
        "Ns.Type+<>c.<ontick>b")]
    [InlineData(
        "at Ns.Type.<onTick>b__3(Agent a)</ontick></li>",
        "Ns.Type.<ontick>b")]
    [InlineData(
        "at void Ns.Type.<LoadAsync>d__5.MoveNext()",
        "Ns.Type.<loadasync>d.MoveNext")]
    [InlineData("at void <Module>.Init()", "<module>.Init")]
    [InlineData(
        "at void Ns.Type.<<LoadAsync>b__0>d.MoveNext()",
        "Ns.Type.<<loadasync>b>d.MoveNext")]
    [InlineData(
        "at void Ns.Type.<<LoadAsync>g__Local|0_1>d.MoveNext()",
        "Ns.Type.<<loadasync>g>d.MoveNext")]
    [InlineData("at Ns.Type.Method_Patch", "Ns.Type.Method_Patch")]
    [InlineData("at Ns.Type.Method_Patch12", "Ns.Type.Method")]
    public void NormaliseFrame_ReducesToBareMethodName(string line, string expected)
    {
        Assert.Equal(expected, CrashReportFingerprint.NormaliseFrame(line));
    }

    [Fact]
    public void KeyFrames_TakesTheLastExceptionInTheChain()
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

        Assert.Equal(new[] { "Inner.Thrower.Throw", "Inner.Caller.Call" }, CrashReportFingerprint.KeyFrames(text));
    }

    [Fact]
    public void KeyFrames_WithoutInnerException_TakesTheWholeText()
    {
        var text = "Exception information\nCallStack:\n   at A.B.C()\n   not a frame\n   at D.E.F()\n";

        Assert.Equal(new[] { "A.B.C", "D.E.F" }, CrashReportFingerprint.KeyFrames(text));
    }

    [Fact]
    public void Compute_KeepsOnlyTheFirstFiveFrames()
    {
        var five = "CallStack:\n" + string.Join("\n", Enumerable.Range(0, 5).Select(i => $"at A.B.M{i}()"));

        Assert.Equal(
            CrashReportFingerprint.Compute(NullReference, five, Url),
            CrashReportFingerprint.Compute(NullReference, five + "\nat A.B.Extra()", Url));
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

        Assert.Equal(CrashReportFingerprint.Compute(NullReference, json, Url), CrashReportFingerprint.Compute(NullReference, legacy, OtherUrl));
    }

    [Fact]
    public void Compute_SeparatesExceptionTypes()
    {
        var text = "at A.B.C()";

        Assert.NotEqual(
            CrashReportFingerprint.Compute(NullReference, text, Url),
            CrashReportFingerprint.Compute(ExceptionTypeId.From("System.InvalidOperationException"), text, Url));
    }

    [Fact]
    public void KeyFrames_PatchingLibraryOnly_AppendsTheFirstFrameOutsideIt()
    {
        Assert.Equal(
            new[] { "HarmonyLib.PatchClassProcessor.PatchWithAttributes", "HarmonyLib.PatchClassProcessor.Patch", "GovernorsHandleIssues.SubModule.OnBeforeInitialModuleScreenSetAsRoot" },
            CrashReportFingerprint.KeyFrames(HarmonyFailure));
    }

    [Fact]
    public void Compute_PatchingLibraryOnly_SeparatesModsButNotCaptureDepth()
    {
        var otherMod = HarmonyFailure.Replace("GovernorsHandleIssues", "PartyAndClanLimitExtender");
        var deeper = HarmonyFailure.Replace("OnApplicationTick(float dt)", "OnApplicationTick(float dt)\n   at void TaleWorlds.Engine.ManagedExtensions.Tick()\n   at void TaleWorlds.Engine.Main.Loop()");

        Assert.NotEqual(CrashReportFingerprint.Compute(NullReference, HarmonyFailure, Url), CrashReportFingerprint.Compute(NullReference, otherMod, Url));
        Assert.Equal(CrashReportFingerprint.Compute(NullReference, HarmonyFailure, Url), CrashReportFingerprint.Compute(NullReference, deeper, OtherUrl));
    }

    [Fact]
    public void KeyFrames_PatchingLibraryWithRuntimeFrames_StillAppendsTheModFrame()
    {
        // The innermost exception is last in the text.
        var withRuntime = HarmonyFailure.TrimEnd() + "\n   at void System.Collections.Generic.List<T>.ForEach(Action<T> action)\n";

        Assert.Equal(
            new[] { "HarmonyLib.PatchClassProcessor.PatchWithAttributes", "HarmonyLib.PatchClassProcessor.Patch", "System.Collections.Generic.List.ForEach", "GovernorsHandleIssues.SubModule.OnBeforeInitialModuleScreenSetAsRoot" },
            CrashReportFingerprint.KeyFrames(withRuntime));
    }

    [Fact]
    public void KeyFrames_RuntimeFramesOnly_AppendNothing()
    {
        const string text = "Exception information\nCallStack:\n   at System.ThrowHelper.ThrowKeyNotFoundException()\n\nInner Exception information\nCallStack:\n   at System.Collections.Generic.Dictionary.get_Item(TKey key)\n";

        Assert.Equal(new[] { "System.Collections.Generic.Dictionary.get_Item" }, CrashReportFingerprint.KeyFrames(text));
    }

    [Fact]
    public void Compute_WithoutFrames_KeysOnThePublicReportId()
    {
        const string text = "\nException information\nType: System.NullReferenceException\nMessage: m\nCallStack:\n<ol>\n\n";

        Assert.NotEqual(CrashReportFingerprint.Compute(NullReference, text, Url), CrashReportFingerprint.Compute(NullReference, text, OtherUrl));
        Assert.Equal(CrashReportFingerprint.Compute(NullReference, text, Url), CrashReportFingerprint.Compute(NullReference, text, Url + "/"));
        Assert.Equal("2A3B4C5D", CrashReportFingerprint.PublicReportId(Url));
    }

    public static IEnumerable<object[]> Fixtures()
    {
        yield return new object[] { (byte) 12, "v12.html", "System.IO.FileNotFoundException", new[] { "System.Reflection.RuntimeAssembly.GetType" } };
        yield return new object[] { (byte) 13, "v13.json", "System.TypeLoadException", new[] { "System.RuntimeTypeHandle.GetTypeByName" } };
        yield return new object[] { (byte) 14, "v14.json", "System.NullReferenceException", new[] { "HarmonyLib.PatchProcessor.Patch", "Bannerlord.UIExtenderEx.Prefabs2.PrefabComponent.Patch" } };
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void SearchEntity_KeysOnTheKeyFrames(byte version, string fixture, string exceptionType, string[] frames)
    {
        var response = CrashReportParityTests.Read(version, CrashReportParityTests.Fixture(fixture));
        CrashReportParseResults.ToEntity(NullLogger.Instance, response, TenantId.Bannerlord, CrashReportFileId.From("FIXTURE0001"),
            CrashReportUrl.From("https://crash.example/FIXTURE0001"), Instant.FromUtc(2026, 12, 1, 10, 30), version, out var entity);
        Assert.NotNull(entity);

        var search = CrashReportSearchEntity.Create(entity!);

        Assert.Equal(exceptionType, (string) search.LastExceptionTypeId);
        Assert.Equal(frames, CrashReportFingerprint.KeyFrames(search.Exception));
        Assert.Equal(CrashReportFingerprint.Compute(search.LastExceptionTypeId, search.Exception, (string) search.Url), search.Fingerprint);
    }
}
