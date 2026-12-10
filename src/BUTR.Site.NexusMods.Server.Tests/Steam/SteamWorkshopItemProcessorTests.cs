using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Steam;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessSteamWorkshopItemsSample;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;

using Moq;

using NodaTime;

using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Server.Tests.Steam;

// An unavailable parsing service stops the run and leaves the item untouched; one that died on the item charges it
// an attempt, so a file that kills the service is given up on after MaxFailedAttempts.
public sealed class SteamWorkshopItemProcessorTests
{
    private const uint AppId = 261550;

    private sealed class FakeDepotClient : ISteamDepotClient
    {
        public bool IsConfigured => true;

        public Task<SteamDepotGrant> GetWorkshopGrantAsync(uint appId, ulong manifestId, CancellationToken ct) =>
            Task.FromResult(new SteamDepotGrant(AppId, manifestId, 1, new byte[32], new[] { "https://content.example/" }));
    }

    private sealed class FakeParsingClient : IParsingClient
    {
        private readonly Func<Exception> _fail;
        public int Requests;

        public FakeParsingClient(Func<Exception> fail)
        {
            _fail = fail;
        }

        public Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct) => throw new NotSupportedException();

        public Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct)
        {
            Interlocked.Increment(ref Requests);
            return Task.FromException<ModParseResponse>(_fail());
        }

        public Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeSteamApiClient : ISteamAPIClient
    {
        private readonly SteamWorkshopItemInfo[] _items;

        public FakeSteamApiClient(params SteamWorkshopItemInfo[] items)
        {
            _items = items;
        }

        public async IAsyncEnumerable<SteamWorkshopItemInfo> GetAllWorkshopItemsAsync(uint appId, [EnumeratorCancellation] CancellationToken ct)
        {
            foreach (var item in _items)
            {
                await Task.Yield();
                yield return item;
            }
        }

        public Task<SteamUserInfoModel?> GetUserInfoAsync(SteamUserId steamUserId, CancellationToken ct) => throw new NotSupportedException();
        public Task<SteamWorkshopItemInfo?> GetWorkshopInfoAsync(SteamWorkshopModId workshopModId, CancellationToken ct) => throw new NotSupportedException();
        public IAsyncEnumerable<SteamWorkshopItemInfo> GetRecentlyUpdatedWorkshopItemsAsync(uint appId, Instant updatedSince, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsOwningGameAsync(SteamUserId steamUserId, uint appId, CancellationToken ct) => throw new NotSupportedException();
        public Task<SteamWorkshopItemInfo?> GetOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, SteamWorkshopModId workshopModId, CancellationToken ct) => throw new NotSupportedException();
        public Task<List<SteamWorkshopItemInfo>> GetAllOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, CancellationToken ct) => throw new NotSupportedException();
    }

    private static SteamWorkshopItemInfo Item(int id) =>
        new((int) AppId, SteamUserId.From("76561197960287930"), SteamWorkshopModId.From(id.ToString()), $"Item {id}", (5000 + id).ToString());

    private static ITenantContextAccessor Tenant() => Mock.Of<ITenantContextAccessor>(x => x.Current == TenantId.Bannerlord);

    private static SteamWorkshopItemProcessor Processor(IParsingClient client, ModProcessingDatabase db) =>
        new(Tenant(), db.Factory(), new FakeDepotClient(), client, Mock.Of<IModuleDistributionNotifier>(), TimeProvider.System);

    private static ParsingUnavailableException Unavailable() => new("The parsing service could not be reached.");

    [Fact]
    public async Task ServiceUnavailable_RecordsNothing_AndStopsTheRun()
    {
        var db = new ModProcessingDatabase();

        var e = await Assert.ThrowsAsync<ParsingUnavailableException>(() => Processor(new FakeParsingClient(Unavailable), db).ProcessItemAsync(Item(1), force: false, CancellationToken.None));

        Assert.True(SteamWorkshopItemProcessor.StopsRun(e));
        Assert.Empty(db.Recorded);
    }

    [Fact]
    public async Task ServiceDiedOnTheItem_CountsAnAttempt()
    {
        var db = new ModProcessingDatabase();
        var client = new FakeParsingClient(() => new ParsingInterruptedException("The parsing service took the request but its answer broke off.", new HttpRequestException(HttpRequestError.ResponseEnded, "The response ended prematurely.")));

        var result = await Processor(client, db).ProcessItemAsync(Item(1), force: false, CancellationToken.None);

        var record = Assert.Single(db.Recorded);
        Assert.Equal(ModFileProcessStatus.Failed, record.Status);
        Assert.Equal(1, record.AttemptCount);
        Assert.IsType<ParsingInterruptedException>(Assert.Single(result.Exceptions).InnerException);
    }

    [Fact]
    public void DepotOutage_StillStopsTheRun() =>
        Assert.True(SteamWorkshopItemProcessor.StopsRun(new SteamDepotUnavailableException("Timed out logging on to Steam.")));

    [Fact]
    public async Task SampleRun_StopsAtTheOutage()
    {
        var db = new ModProcessingDatabase();
        var client = new FakeParsingClient(Unavailable);
        var handler = new ProcessSteamWorkshopItemsSampleCommandHandler(Tenant(), new FakeSteamApiClient(Item(1), Item(2), Item(3)), new FakeDepotClient(), Processor(client, db));

        var (processed, exceptions) = (await handler.Handle(new ProcessSteamWorkshopItemsSampleCommand(10), CancellationToken.None)).Value;

        Assert.Equal(1, client.Requests);
        Assert.Equal(0, processed);
        Assert.IsType<ParsingUnavailableException>(Assert.Single(exceptions));
        Assert.Empty(db.Recorded);
    }
}
