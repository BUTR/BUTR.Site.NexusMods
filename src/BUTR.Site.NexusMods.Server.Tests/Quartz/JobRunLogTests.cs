using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Services;
using BUTR.Site.NexusMods.Server.Utils.Quartz;

using Microsoft.Extensions.DependencyInjection;

using Serilog.Events;
using Serilog.Parsing;

using System.IO.Compression;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.Quartz;

public sealed class JobRunLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "butr-quartz-runs-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private JobRunLog Open() => JobRunLog.Open(_directory, TenantId.Bannerlord, "42", DateTimeOffset.UtcNow);

    [Fact]
    public void LiveLines_ReadAfterACursor_AndStoredCopyMatches()
    {
        var run = Open();
        for (var i = 1; i <= 5; i++)
            run.Write(DateTimeOffset.UtcNow, "Information", "Test", "line " + i);

        var live = run.ReadLive(after: 2, max: 100);
        Assert.Equal(new[] { 3, 4, 5 }, live.Select(x => x.Number));
        Assert.Equal("line 3", live[0].Message);

        var stored = run.Close();
        run.Delete();

        Assert.False(File.Exists(run.FilePath));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, JobRunLog.ReadStored(stored, after: 0, max: 100).Select(x => x.Number));
        Assert.Equal(new[] { 5 }, JobRunLog.ReadStored(stored, after: 4, max: 100).Select(x => x.Number));
    }

    [Fact]
    public void LinesPastTheCap_AreDropped_AndMarkTheLogTruncated()
    {
        var run = Open();
        for (var i = 0; i < JobRunLog.MaxLines + 3; i++)
            run.Write(DateTimeOffset.UtcNow, "Information", null, "x");

        Assert.Equal(JobRunLog.MaxLines, run.LineCount);
        Assert.True(run.IsTruncated);
        run.Close();
        run.Delete();
    }

    [Fact]
    public void LongMessage_IsCut()
    {
        var run = Open();
        run.Write(DateTimeOffset.UtcNow, "Information", null, new string('a', JobRunLog.MaxMessageLength * 2));

        var line = Assert.Single(run.ReadLive(0, 10));
        Assert.Equal(JobRunLog.MaxMessageLength + 1, line.Message.Length);
        run.Close();
        run.Delete();
    }

    [Fact]
    public void LineBeingWritten_IsLeftForTheNextRead()
    {
        var run = Open();
        run.Write(DateTimeOffset.UtcNow, "Information", null, "whole");
        var stored = run.Close();
        run.Delete();

        using var text = new MemoryStream();
        using (var gzip = new GZipStream(new MemoryStream(stored), CompressionMode.Decompress))
            gzip.CopyTo(text);
        var withPartialLine = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(text.ToArray()) + "{\"number\":2,\"timest");
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(withPartialLine);

        var lines = JobRunLog.ReadStored(compressed.ToArray(), 0, 10);

        Assert.Equal("whole", Assert.Single(lines).Message);
    }

    [Fact]
    public async Task Sink_WritesOnlyEventsOfTheRunsAsyncFlow()
    {
        var sink = new QuartzRunLogs(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
        var run = Open();

        sink.Emit(Event("before the run"));
        await Task.Run(async () =>
        {
            JobRunLog.Current = run;
            sink.Emit(Event("in the run"));
            await Task.Run(() => sink.Emit(Event("in a task the run started")));
        });
        sink.Emit(Event("after the run"));

        var messages = run.ReadLive(0, 10).Select(x => x.Message).ToArray();
        Assert.Equal(new[] { "in the run", "in a task the run started" }, messages);
        run.Close();
        run.Delete();
    }

    private static LogEvent Event(string text) =>
        new(DateTimeOffset.UtcNow, LogEventLevel.Information, null, new MessageTemplateParser().Parse(text), Array.Empty<LogEventProperty>());
}
