using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests.Hosting;

public sealed class ClientAbortedRequestsTests
{
    // Mirrors Kestrel: the status code is read-only once headers are sent.
    private sealed class StartedResponseFeature : IHttpResponseFeature
    {
        public int StatusCode
        {
            get => StatusCodes.Status200OK;
            set => throw new InvalidOperationException("StatusCode cannot be set because the response has already started.");
        }
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = Stream.Null;
        public bool HasStarted => true;
        public void OnStarting(Func<object, Task> callback, object state) { }
        public void OnCompleted(Func<object, Task> callback, object state) { }
    }

    private static DefaultHttpContext AbortedContext()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        return new DefaultHttpContext { RequestAborted = cts.Token };
    }

    private static RequestDelegate Throws(Exception exception) => _ => Task.FromException(exception);

    [Fact]
    public async Task AbortBeforeResponse_Sets499()
    {
        var context = AbortedContext();

        await ClientAbortedRequests.InvokeAsync(context, Throws(new OperationCanceledException()));

        Assert.Equal(ClientAbortedRequests.StatusCode, context.Response.StatusCode);
    }

    [Fact]
    public async Task AbortAfterResponseStarted_IsSwallowed_WithoutTouchingStatus()
    {
        var context = AbortedContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        await ClientAbortedRequests.InvokeAsync(context, Throws(new TaskCanceledException()));

        Assert.True(context.Response.HasStarted);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task CancellationWithoutClientAbort_Propagates()
    {
        var context = new DefaultHttpContext();

        await Assert.ThrowsAsync<OperationCanceledException>(() => ClientAbortedRequests.InvokeAsync(context, Throws(new OperationCanceledException())));
    }
}
