using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportGroupSearchRollupTests
{
    private static CrashReportSearchEntity Member(int day, string topModule, string topVersion) => new()
    {
        Id = CrashReportId.From(Guid.NewGuid()),
        TenantId = TenantId.Bannerlord,
        Version = CrashReportVersion.From(14),
        GameVersion = GameVersion.From("v1.2.12"),
        LastExceptionTypeId = ExceptionTypeId.From("System.NullReferenceException"),
        Exception = string.Empty,
        Fingerprint = "FP",
        TopInvolvedModuleId = topModule,
        Url = CrashReportUrl.From($"https://crash.example/{day}"),
        CreatedAt = Instant.FromUtc(2026, 12, day, 0, 0),
        ModuleIds = new[] { topModule },
        ModPairs = Array.Empty<string>(),
        InvolvedModuleIds = new[] { topModule },
        InvolvedModuleVersions = new[] { topVersion },
        InvolvedModuleVersionPairs = new[] { $"{topModule}@{topVersion}" },
    };

    [Fact]
    public void CreateDelta_TakesTopModuleFromNewestMember()
    {
        var delta = CrashReportGroupSearchEntity.CreateDelta(new[] { Member(2, "Mod.B", "v2"), Member(5, "Mod.A", "v1"), Member(3, "Mod.C", "v3") });

        Assert.Equal("Mod.A", delta.TopInvolvedModuleId);
        Assert.Equal("v1", delta.TopInvolvedModuleVersion);
        Assert.Equal(new[] { "Mod.B", "Mod.A", "Mod.C" }, delta.InvolvedModuleIds);
    }

    [Fact]
    public void MergedWith_ReplacesTopModuleOnlyWithANewerDelta()
    {
        var stored = CrashReportGroupSearchEntity.CreateDelta(new[] { Member(5, "Mod.A", "v1") });

        var older = stored.MergedWith(CrashReportGroupSearchEntity.CreateDelta(new[] { Member(4, "Mod.B", "v2") }));
        var newer = stored.MergedWith(CrashReportGroupSearchEntity.CreateDelta(new[] { Member(6, "Mod.B", "v2") }));

        Assert.Equal(("Mod.A", "v1"), (older.TopInvolvedModuleId, older.TopInvolvedModuleVersion));
        Assert.Equal(("Mod.B", "v2"), (newer.TopInvolvedModuleId, newer.TopInvolvedModuleVersion));
        Assert.Equal(new[] { "Mod.A", "Mod.B" }, newer.InvolvedModuleIds);
    }
}
