using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.ProcessCrashReports;
using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Options;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// How ingest treats the parsing side's answers: a service that is down stops the batch with nothing recorded; a report
// the service could not finish, or answered as failed, is that report's counted failure, like an unparseable one was.
public sealed class CrashReportIngestParsingTests
{
    private sealed class FakeParsingClient : IParsingClient
    {
        private readonly Func<byte, string, CrashReportParseResponse> _respond;
        public readonly List<(byte Version, CrashReportParseOrigin Origin)> Calls = new();

        public FakeParsingClient(Func<byte, string, CrashReportParseResponse> respond) => _respond = respond;

        public Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct) => throw new NotSupportedException();

        public Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct) => throw new NotSupportedException();

        public Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct)
        {
            lock (Calls)
                Calls.Add((version, origin));
            return Task.FromResult(_respond(version, Encoding.UTF8.GetString(content.Span)));
        }
    }

    private sealed class Database
    {
        public readonly List<CrashReportProcessedFileEntity> Recorded = new();
        public readonly List<CrashReportEntity> Reports = new();
        public int Writes;

        public IUnitOfWorkFactory Factory()
        {
            var factory = new Mock<IUnitOfWorkFactory>();
            factory.Setup(x => x.CreateUnitOfRead()).Returns(() => UnitOfRead());
            factory.Setup(x => x.CreateUnitOfRead(It.IsAny<TenantId>())).Returns(() => UnitOfRead());
            factory.Setup(x => x.CreateUnitOfWrite()).Returns(() => UnitOfWrite());
            factory.Setup(x => x.CreateUnitOfWrite(It.IsAny<TenantId>())).Returns(() => UnitOfWrite());
            return factory.Object;
        }

        private static IUnitOfRead UnitOfRead()
        {
            var unitOfRead = new Mock<IUnitOfRead>();
            unitOfRead.Setup(x => x.Query<CrashReportToFileIdEntity>()).Returns(() => new AsyncQueryable<CrashReportToFileIdEntity>(Array.Empty<CrashReportToFileIdEntity>()));
            unitOfRead.Setup(x => x.Query<CrashReportProcessedFileEntity>()).Returns(() => new AsyncQueryable<CrashReportProcessedFileEntity>(Array.Empty<CrashReportProcessedFileEntity>()));
            unitOfRead.Setup(x => x.Query<CrashReportEntity>()).Returns(() => new AsyncQueryable<CrashReportEntity>(Array.Empty<CrashReportEntity>()));
            return unitOfRead.Object;
        }

        private IUnitOfWrite UnitOfWrite()
        {
            Writes++;
            var unitOfWrite = new Mock<IUnitOfWrite>();
            unitOfWrite.Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
                .Returns((Func<CancellationToken, Task> operation, CancellationToken ct) => operation(ct));
            unitOfWrite.Setup(x => x.AddOrIgnoreRangeAsync(It.IsAny<IReadOnlyCollection<CrashReportProcessedFileEntity>>(), It.IsAny<CancellationToken>()))
                .Callback((IReadOnlyCollection<CrashReportProcessedFileEntity> entities, CancellationToken _) => Recorded.AddRange(entities))
                .Returns(Task.CompletedTask);
            unitOfWrite.Setup(x => x.AddOrIgnoreRangeAsync(It.IsAny<IReadOnlyCollection<CrashReportEntity>>(), It.IsAny<CancellationToken>()))
                .Callback((IReadOnlyCollection<CrashReportEntity> entities, CancellationToken _) => Reports.AddRange(entities))
                .Returns(Task.CompletedTask);
            unitOfWrite.Setup(x => x.AddOrUpdateAsync(It.IsAny<CrashReportProcessedFileEntity>(), It.IsAny<Expression<Func<CrashReportProcessedFileEntity, CrashReportProcessedFileEntity, CrashReportProcessedFileEntity>>>(), It.IsAny<CancellationToken>()))
                .Callback((CrashReportProcessedFileEntity entity, Expression<Func<CrashReportProcessedFileEntity, CrashReportProcessedFileEntity, CrashReportProcessedFileEntity>> _, CancellationToken _) => Recorded.Add(entity))
                .Returns(Task.CompletedTask);
            return unitOfWrite.Object;
        }
    }

    private sealed class FakeCrashReporterClient : ICrashReporterClient
    {
        public Task<byte[]?> GetCrashReportAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct) => Task.FromResult<byte[]?>(Encoding.UTF8.GetBytes(CrashReportParityTests.Fixture("v12.html")));
        public Task<byte[]?> GetCrashReportJsonAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct) => Task.FromResult<byte[]?>(Encoding.UTF8.GetBytes(CrashReportParityTests.Fixture("v14.json")));
        public IAsyncEnumerable<CrashReportFileId> GetAllFilenamesAsync(TenantId tenant, CancellationToken ct) => throw new NotSupportedException();
        public IAsyncEnumerable<CrashReportFileMetadata> GetNewCrashReportMetadatasAsync(TenantId tenant, DateTime dateTime, CancellationToken ct) => throw new NotSupportedException();
        public IAsyncEnumerable<CrashReportFileMetadata> GetCrashReportMetadatasAsync(TenantId tenant, IEnumerable<CrashReportFileId> filenames, CancellationToken ct) => throw new NotSupportedException();
    }

    private static CrashReportBatchedHandler Handler(IParsingClient parsingClient, Database db)
    {
        var tenant = new Mock<ITenantContextAccessor>();
        tenant.Setup(x => x.Current).Returns(TenantId.Bannerlord);
        return new CrashReportBatchedHandler(
            NullLogger<CrashReportBatchedHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(new CrashReporterOptions { Endpoint = "https://crash.example/", Username = "u", Password = "p" }),
            db.Factory(),
            new FakeCrashReporterClient(),
            parsingClient,
            tenant.Object,
            TimeProvider.System);
    }

    private static CrashReportFileMetadata[] Batch(byte version, int count = 3) => Enumerable.Range(1, count)
        .Select(i => new CrashReportFileMetadata(CrashReportFileId.From($"FILE{i:D4}X"), CrashReportId.From(Guid.NewGuid()), version, DateTimeOffset.UtcNow))
        .ToArray();

    private static CrashReportParseResponse InProcess(byte version, string content) => CrashReportParityTests.Read(version, content);

    [Fact]
    public async Task ServiceUnavailable_StopsTheBatch_AndRecordsNothing()
    {
        var db = new Database();
        var parsed = 0;
        var client = new FakeParsingClient((version, content) => Interlocked.Increment(ref parsed) == 2
            ? throw new ParsingUnavailableException("The parsing service could not be reached.")
            : InProcess(version, content));

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => Handler(client, db).HandleBatchAsync(Batch(14), CancellationToken.None));

        Assert.Equal(0, db.Writes);
        Assert.Empty(db.Recorded);
        Assert.Empty(db.Reports);
    }

    [Fact]
    public async Task Interrupted_IsTheReportsCountedFailure()
    {
        var db = new Database();
        var client = new FakeParsingClient((_, _) => throw new ParsingInterruptedException("The parsing service took the request but its answer broke off.", new HttpRequestException("reset")));

        await Handler(client, db).HandleBatchAsync(Batch(14, 2), CancellationToken.None);

        Assert.Equal(2, db.Recorded.Count);
        Assert.All(db.Recorded, x => Assert.Equal((CrashReportFileProcessStatus.Failed, 1), (x.Status, x.AttemptCount)));
        Assert.Empty(db.Reports);
    }

    [Fact]
    public async Task FailedAnswer_IsTheReportsCountedFailure()
    {
        var db = new Database();
        var client = new FakeParsingClient((_, _) => CrashReportParseResponse.Failed("not a report"));

        await Handler(client, db).HandleBatchAsync(Batch(13, 1), CancellationToken.None);

        Assert.Equal(CrashReportFileProcessStatus.Failed, Assert.Single(db.Recorded).Status);
    }

    [Theory]
    [InlineData(15, CrashReportFileProcessStatus.UnhandledVersion)]
    // A worker that calls a handled version unhandled would make the file terminal: it is read as a failure instead.
    [InlineData(14, CrashReportFileProcessStatus.Failed)]
    public async Task UnhandledVersionAnswer_IsBelievedOnlyForUnhandledVersions(byte version, CrashReportFileProcessStatus expected)
    {
        var db = new Database();
        var client = new FakeParsingClient((_, _) => CrashReportParseResponse.UnhandledVersion());

        await Handler(client, db).HandleBatchAsync(Batch(version, 1), CancellationToken.None);

        Assert.Equal(expected, Assert.Single(db.Recorded).Status);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(14)]
    public async Task ParsedReports_AreWritten_ThroughTheIngestSlots(byte version)
    {
        var db = new Database();
        var client = new FakeParsingClient(InProcess);

        var written = await Handler(client, db).HandleBatchAsync(Batch(version, 1), CancellationToken.None);

        Assert.Equal(1, written);
        Assert.Single(db.Reports);
        Assert.Empty(db.Recorded);
        Assert.All(client.Calls, x => Assert.Equal((version, CrashReportParseOrigin.Ingest), x));
    }

    private sealed class ThrowingBatchedHandler : ICrashReportBatchedHandler
    {
        public Task<int> HandleBatchAsync(IEnumerable<CrashReportFileMetadata> requests, CancellationToken ct) =>
            throw new ParsingUnavailableException("The parsing service could not be reached.", new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused"));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class ListingClient : ICrashReporterClient
    {
        public Task<byte[]?> GetCrashReportAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct) => throw new NotSupportedException();
        public Task<byte[]?> GetCrashReportJsonAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct) => throw new NotSupportedException();
        public IAsyncEnumerable<CrashReportFileId> GetAllFilenamesAsync(TenantId tenant, CancellationToken ct) => throw new NotSupportedException();
        public IAsyncEnumerable<CrashReportFileMetadata> GetCrashReportMetadatasAsync(TenantId tenant, IEnumerable<CrashReportFileId> filenames, CancellationToken ct) => throw new NotSupportedException();

        public async IAsyncEnumerable<CrashReportFileMetadata> GetNewCrashReportMetadatasAsync(TenantId tenant, DateTime dateTime, [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            foreach (var metadata in Batch(14))
                yield return metadata;
        }
    }

    [Fact]
    public async Task Run_ReportsTheOutage()
    {
        var tenant = new Mock<ITenantContextAccessor>();
        tenant.Setup(x => x.Current).Returns(TenantId.Bannerlord);
        var handler = new ProcessCrashReportsCommandHandler(tenant.Object, new ThrowingBatchedHandler(), new ListingClient(), NullLogger<ProcessCrashReportsCommandHandler>.Instance);

        var result = await handler.Handle(new ProcessCrashReportsCommand(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("parsing service could not be reached", result.Error!.Message);
    }
}
