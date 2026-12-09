using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

// RunAsync's aggregation is what the job reports are built from: Processed counts mods that were listed and handled,
// deferred files are kept apart from failures, and a throwing processor becomes a labelled failure.
public sealed class ModProcessingRunTests
{
    [Fact]
    public async Task RunAsync_SeparatesProcessedFailedDeferredAndSkipped()
    {
        var (processed, exceptions, deferred) = await ModProcessing.RunAsync(
            new[] { 1, 2, 3, 4 },
            (item, _) => Task.FromResult(item switch
            {
                1 => ModProcessResult.Handled(Array.Empty<Exception>()),
                2 => ModProcessResult.Handled(new[] { new Exception("failed 2") }, new[] { new Exception("deferred 2a"), new Exception("deferred 2b") }),
                3 => ModProcessResult.Skipped,
                _ => ModProcessResult.NotFound,
            }),
            static item => $"item {item}",
            isFatal: null,
            maxConcurrency: 2,
            CancellationToken.None);

        Assert.Equal(2, processed);
        Assert.Equal("failed 2", Assert.Single(exceptions).Message);
        Assert.Equal(2, deferred.Count);
    }

    [Fact]
    public async Task RunAsync_ThrowingProcessor_IsALabelledFailure_NotADeferral()
    {
        var (processed, exceptions, deferred) = await ModProcessing.RunAsync(
            new[] { 7 },
            (_, _) => Task.FromException<ModProcessResult>(new InvalidOperationException("boom")),
            static item => $"Mod Id: {item}",
            isFatal: null,
            maxConcurrency: 1,
            CancellationToken.None);

        Assert.Equal(0, processed);
        Assert.Empty(deferred);
        var failure = Assert.Single(exceptions);
        Assert.Equal("Mod Id: 7", failure.Message);
        Assert.Equal("boom", failure.InnerException!.Message);
    }

    [Fact]
    public async Task RunAsync_Outage_StopsTakingItems_AndAnInFlightItemFinishesUncancelled()
    {
        var started = new ConcurrentQueue<int>();
        var outage = new TaskCompletionSource();
        var outageException = new ParsingUnavailableException("The parsing service could not be reached.");

        var (processed, exceptions, deferred) = await ModProcessing.RunAsync(
            Enumerable.Range(1, 10),
            async (item, ct) =>
            {
                started.Enqueue(item);
                if (item == 2)
                {
                    outage.SetResult();
                    throw outageException;
                }
                await outage.Task;
                await Task.Delay(50, CancellationToken.None);
                Assert.False(ct.IsCancellationRequested);
                return ModProcessResult.Handled(Array.Empty<Exception>());
            },
            static item => $"Mod Id: {item}",
            NexusModsModProcessor.StopsRun,
            maxConcurrency: 2,
            CancellationToken.None);

        Assert.Equal(new[] { 1, 2 }, started.OrderBy(x => x));
        Assert.Equal(1, processed);
        Assert.Same(outageException, Assert.Single(exceptions));
        Assert.Empty(deferred);
    }
}