using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using System.Data.Common;
using System.Net;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportIngestRobustnessTests
{
    private static CrashReporterClient Client(string listing) => new(
        new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(listing, Encoding.UTF8, "application/json"),
        }))
        {
            BaseAddress = new Uri("https://crash.example/"),
        },
        NullLogger<CrashReporterClient>.Instance);

    [Fact]
    public async Task NewCrashReportListing_SkipsMalformedEntries_AndKeepsTheRest()
    {
        const string listing = """
        [
          {"file":"GOOD1","id":"0190a1b2-0000-7000-8000-000000000001","version":14,"date":"2026-12-01T10:00:00+00:00"},
          {"file":"BADID","id":"not-a-guid","version":14,"date":"2026-12-01T10:00:00+00:00"},
          {"file":"BADVERSION","id":"0190a1b2-0000-7000-8000-000000000002","version":300,"date":"2026-12-01T10:00:00+00:00"},
          {"id":"0190a1b2-0000-7000-8000-000000000003","version":14,"date":"2026-12-01T10:00:00+00:00"},
          {"file":"NODATE","id":"0190a1b2-0000-7000-8000-000000000004","version":14},
          null,
          42,
          {"file":"GOOD2","id":"0190a1b2-0000-7000-8000-000000000005","version":13,"date":"2026-12-01T11:00:00+00:00"}
        ]
        """;

        var entries = new List<string>();
        await foreach (var entry in Client(listing).GetNewCrashReportMetadatasAsync(TenantId.Bannerlord, DateTime.UtcNow, CancellationToken.None))
            entries.Add(entry.FileId.Value);

        Assert.Equal(new[] { "GOOD1", "GOOD2" }, entries);
    }

    [Fact]
    public async Task FilenameListing_SkipsMalformedEntries_AndKeepsTheRest()
    {
        var tooLong = new string('A', CrashReportFileId.MaxLength + 1);
        var listing = $"""["FILE1", 7, "", null, "{tooLong}", "FILE2"]""";

        var entries = new List<string>();
        await foreach (var entry in Client(listing).GetAllFilenamesAsync(TenantId.Bannerlord, CancellationToken.None))
            entries.Add(entry.Value);

        Assert.Equal(new[] { "FILE1", "FILE2" }, entries);
    }

    [Fact]
    public void LegacyCrashReportId_IsStablePerTenantAndFile()
    {
        var a = CrashReportParseResults.LegacyCrashReportId(TenantId.Bannerlord, CrashReportFileId.From("ABC123"));

        Assert.NotEqual(Guid.Empty, a);
        Assert.Equal(a, CrashReportParseResults.LegacyCrashReportId(TenantId.Bannerlord, CrashReportFileId.From("ABC123")));
        Assert.NotEqual(a, CrashReportParseResults.LegacyCrashReportId(TenantId.Bannerlord, CrashReportFileId.From("ABC124")));
        Assert.NotEqual(a, CrashReportParseResults.LegacyCrashReportId(TenantId.Rimworld, CrashReportFileId.From("ABC123")));
    }

    private sealed class FakeDbException : DbException
    {
        private readonly string? _sqlState;
        private readonly bool _isTransient;

        public FakeDbException(string? sqlState, bool isTransient = false) : base("db failure")
        {
            _sqlState = sqlState;
            _isTransient = isTransient;
        }

        public override string? SqlState => _sqlState;
        public override bool IsTransient => _isTransient;
    }

    [Theory]
    [InlineData("54000")] // index row too large
    [InlineData("22021")] // invalid byte sequence
    [InlineData("23505")] // unique violation
    public void ClassifyWriteFailure_DataErrors_AreReportFailures(string sqlState)
    {
        var e = new DbUpdateException("wrapped", new FakeDbException(sqlState));
        Assert.Equal(CrashReportBatchedHandler.WriteFailureKind.Report, CrashReportBatchedHandler.ClassifyWriteFailure(e));
    }

    [Theory]
    [InlineData("08006")] // connection failure
    [InlineData("57P01")] // admin shutdown
    [InlineData("53300")] // too many connections
    public void ClassifyWriteFailure_DatabaseUnavailable_IsSystemic(string sqlState)
    {
        var e = new InvalidOperationException("transient", new FakeDbException(sqlState));
        Assert.Equal(CrashReportBatchedHandler.WriteFailureKind.Systemic, CrashReportBatchedHandler.ClassifyWriteFailure(e));
    }

    [Fact]
    public void ClassifyWriteFailure_TransientOrTimeout_IsSystemic()
    {
        Assert.Equal(CrashReportBatchedHandler.WriteFailureKind.Systemic, CrashReportBatchedHandler.ClassifyWriteFailure(new FakeDbException(null, isTransient: true)));
        Assert.Equal(CrashReportBatchedHandler.WriteFailureKind.Systemic, CrashReportBatchedHandler.ClassifyWriteFailure(new Exception("x", new TimeoutException())));
    }

    [Fact]
    public void ClassifyWriteFailure_RaisedByTriggerOrNonDatabase()
    {
        Assert.Equal(CrashReportBatchedHandler.WriteFailureKind.Unknown, CrashReportBatchedHandler.ClassifyWriteFailure(new FakeDbException("P0001")));
        Assert.Equal(CrashReportBatchedHandler.WriteFailureKind.Report, CrashReportBatchedHandler.ClassifyWriteFailure(new ArgumentException("bad value")));
    }
}
