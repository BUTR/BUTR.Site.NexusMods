using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests;

// Each file of a mod is stored in its own transaction under the mod lock: one file that cannot be stored is recorded
// as failed without taking the others down, and a file another pass recorded meanwhile is not charged twice.
public sealed class ModProcessingStoreTests
{
    private static readonly TenantId Tenant = TenantId.Bannerlord;
    private static readonly ModProviderModId ModId = ModProviderModId.From("3174");
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 1, 0, 0);

    private static ModProcessedFileEntity Row(string fileId, ModFileProcessStatus status, int attempts) => new()
    {
        TenantId = Tenant,
        ModProviderType = ModProviderType.NexusModsMod,
        ModId = ModId,
        ModProviderFileId = ModProviderFileId.From(fileId),
        Status = status,
        ModuleCount = 0,
        AttemptCount = attempts,
        ProcessedAt = Now - Duration.FromDays(1),
    };

    private static ModLinkedModuleEntity Exposure(string moduleId) => ModLinkedModuleEntity.Create(
        ModListingEntity.CreateUngrouped(Tenant, ModProviderType.NexusModsMod, ModId),
        ModuleEntity.Create(Tenant, ModuleId.From(moduleId)),
        ModToModuleLinkType.ByUnverifiedFileExposure, Now);

    private static Task<IReadOnlyCollection<ModuleId>> Store(ModProcessingDatabase db, string fileId, ProcessedFileState? expected, Func<IUnitOfWrite, CancellationToken, Task<IReadOnlyCollection<ModuleId>>> write, List<Exception> exceptions) =>
        ModProcessing.StoreFileAsync(db.Factory(), Tenant, ModProviderType.NexusModsMod, ModId, ModProviderFileId.From(fileId), expected, Now, write, exceptions, CancellationToken.None);

    private static Func<IUnitOfWrite, CancellationToken, Task<IReadOnlyCollection<ModuleId>>> Writes(params string[] moduleIds) =>
        (_, _) => Task.FromResult<IReadOnlyCollection<ModuleId>>(moduleIds.Select(ModuleId.From).ToArray());

    [Fact]
    public async Task FailingFile_IsRecordedAsFailed_AndTheNextFileStillStores()
    {
        var db = new ModProcessingDatabase();
        var exceptions = new List<Exception>();

        var failed = await Store(db, "1", null, (_, _) => throw new InvalidOperationException("22P05: unsupported Unicode escape sequence"), exceptions);
        var stored = await Store(db, "2", null, Writes("Good.Module"), exceptions);

        Assert.Empty(failed);
        var record = Assert.Single(db.Recorded);
        Assert.Equal("1", record.ModProviderFileId.Value);
        Assert.Equal(ModFileProcessStatus.Failed, record.Status);
        Assert.Equal(1, record.AttemptCount);
        Assert.Contains("22P05", Assert.Single(exceptions).InnerException!.Message);
        Assert.Equal(new[] { ModuleId.From("Good.Module") }, stored);
        Assert.All(db.Locks, key => Assert.Equal(db.Locks[0], key));
        Assert.Equal(3, db.Locks.Count); // failed attempt, failure record, second file
    }

    [Fact]
    public async Task FileRecordedByAnotherPassMeanwhile_IsNotWrittenAgain()
    {
        var db = new ModProcessingDatabase();
        db.Processed.Add(Row("1", ModFileProcessStatus.Failed, 1));
        var written = false;

        // This pass read no row for the file; the concurrent pass has since charged it an attempt.
        var exposed = await Store(db, "1", null, (_, _) =>
        {
            written = true;
            return Task.FromResult<IReadOnlyCollection<ModuleId>>(Array.Empty<ModuleId>());
        }, new List<Exception>());

        Assert.False(written);
        Assert.Empty(exposed);
        Assert.Empty(db.Recorded);
    }

    [Fact]
    public async Task UnchangedState_IsWritten()
    {
        var db = new ModProcessingDatabase();
        db.Processed.Add(Row("1", ModFileProcessStatus.Failed, 1));
        var expected = new ProcessedFileState(ModFileProcessStatus.Failed, 1, Now - Duration.FromDays(1));

        var exposed = await Store(db, "1", expected, Writes("A"), new List<Exception>());

        Assert.Equal(new[] { ModuleId.From("A") }, exposed);
    }

    [Fact]
    public async Task OnlyModulesNotYetExposed_AreReported()
    {
        var db = new ModProcessingDatabase();
        db.Exposures.Add(Exposure("Already.There"));

        var exposed = await Store(db, "1", null, Writes("Already.There", "New.One"), new List<Exception>());

        Assert.Equal(new[] { ModuleId.From("New.One") }, exposed);
    }
}
