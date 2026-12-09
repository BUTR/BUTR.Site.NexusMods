using BUTR.Site.NexusMods.Application.CrashReport.Commands.CleanLegacyCrashReportExceptions;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class LegacyHtmlExceptionTextTests
{
    // As stored for a legacy report before the clean-up.
    private const string Stored = """
Exception information
Type: System.NullReferenceException
Message: Method not found: 'System.Collections.Generic.List`1<taleworlds.campaignsystem.hero> TaleWorlds.CampaignSystem.Hero.get_Children()'.
CallStack:
<ol>
   at void TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyInternal(Clan clan, Kingdom newKingdom)</li>
   at void TaleWorlds.CampaignSystem.MbEvent<t>.InvokeList(EventHandlerRec<t> list, T t)</t></t></li>
   at Dictionary<hero, int=""> TaleWorlds.CampaignSystem.Clan.GetHeirApparents()</hero,></li>
   at void TaleWorlds.MountAndBlade.Module.OnApplicationTick_Patch2(Module this, float dt)</li>
</taleworlds.campaignsystem.hero>
""";

    private const string Cleaned = """
Exception information
Type: System.NullReferenceException
Message: Method not found: 'System.Collections.Generic.List`1<taleworlds.campaignsystem.hero> TaleWorlds.CampaignSystem.Hero.get_Children()'.
CallStack:
   at void TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyInternal(Clan clan, Kingdom newKingdom)
   at void TaleWorlds.CampaignSystem.MbEvent<t>.InvokeList(EventHandlerRec<t> list, T t)
   at Dictionary<hero, int> TaleWorlds.CampaignSystem.Clan.GetHeirApparents()
   at void TaleWorlds.MountAndBlade.Module.OnApplicationTick_Patch2(Module this, float dt)

""";

    [Fact]
    public void Clean_RemovesStoredMarkup()
    {
        Assert.Equal(Cleaned.ReplaceLineEndings("\n"), LegacyHtmlExceptionText.Clean(Stored.ReplaceLineEndings("\n")));
    }

    [Fact]
    public void Clean_IsIdempotent()
    {
        var once = LegacyHtmlExceptionText.Clean(Stored);
        Assert.Equal(once, LegacyHtmlExceptionText.Clean(once));
    }

    [Fact]
    public void Clean_DecodesEntities()
    {
        Assert.Equal("at MCM.ModOptionsVM.<.ctor>b__1(Object _) & more", LegacyHtmlExceptionText.Clean("at MCM.ModOptionsVM.&lt;.ctor&gt;b__1(Object _)</li> &amp; more"));
    }

    [Fact]
    public void Clean_KeepsTheFingerprint()
    {
        var type = ExceptionTypeId.From("System.NullReferenceException");
        const string url = "https://report.butr.link/2A3B4C5D";

        Assert.Equal(CrashReportFingerprint.Compute(type, Stored, url), CrashReportFingerprint.Compute(type, LegacyHtmlExceptionText.Clean(Stored), url));
    }

    [Fact]
    public void Parse_KeepsRawGenericsAsText()
    {
        var html = CrashReportParityTests.Fixture("v12.html").Replace(
            "<li>at System.Reflection.RuntimeAssembly.GetType(String name)</li>",
            "<li>at void TaleWorlds.CampaignSystem.MbEvent<T>.InvokeList(EventHandlerRec<T> list, T t)</li>\n" +
            "<li>at Dictionary<Hero, Int32> TaleWorlds.CampaignSystem.Clan.GetHeirApparents()</li>\n" +
            "<li>at void Ns.Type.<OnTick>b__0(Agent a)</li>").Replace(
            "Message: Could not load file or assembly",
            "Message: List<Hero> could not load file or assembly");

        var response = CrashReportParityTests.Read(12, html);
        var text = response.Report!.ExceptionText;

        Assert.Contains("at void TaleWorlds.CampaignSystem.MbEvent<T>.InvokeList(EventHandlerRec<T> list, T t)\n", text.ReplaceLineEndings("\n"));
        Assert.Contains("at Dictionary<Hero, Int32> TaleWorlds.CampaignSystem.Clan.GetHeirApparents()\n", text.ReplaceLineEndings("\n"));
        Assert.Contains("at void Ns.Type.<OnTick>b__0(Agent a)", text);
        Assert.Contains("at MCM.UI.GUI.ViewModels.ModOptionsVM.<.ctor>b__1(Object _)", text);
        Assert.Contains("Message: List<Hero> could not load file or assembly", text);
        Assert.Contains("& friends.", text);
        Assert.DoesNotContain("</", text);
        Assert.DoesNotContain("<ol>", text);
        Assert.DoesNotContain("&lt;", text);
    }

    [Fact]
    public void LegacyBatch_IsTranslated()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ITenantContextAccessor>());
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextRead>>().CreateDbContext();
        context.CurrentTenant = TenantId.Bannerlord;

        var sql = CleanLegacyCrashReportExceptionsCommandHandler.LegacyBatch(context.Set<CrashReportEntity>(), Guid.NewGuid(), 500).ToQueryString();

        Assert.Contains("c.version::smallint <= 12", sql, StringComparison.Ordinal);
        Assert.Contains("c.id::uuid > @after", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.id", sql, StringComparison.Ordinal);
    }

    private sealed class FakeNpgsqlDataSourceProvider : INpgsqlDataSourceProvider, IDisposable
    {
        private readonly NpgsqlDataSource _dataSource = new NpgsqlDataSourceBuilder("Host=localhost;Database=test;Username=test;Password=test")
            .UseNodaTime()
            .Build();

        public NpgsqlDataSource WriteDataSource() => _dataSource;
        public NpgsqlDataSource ReadDataSource() => _dataSource;
        public void Dispose() => _dataSource.Dispose();
    }
}
