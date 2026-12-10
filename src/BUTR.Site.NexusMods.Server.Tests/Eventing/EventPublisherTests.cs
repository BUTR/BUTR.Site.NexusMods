using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

namespace BUTR.Site.NexusMods.Server.Tests.Eventing;

public sealed class EventPublisherTests
{
    public sealed record TestEvent(int Value) : IAppEvent;

    public sealed record OtherEvent : IAppEvent;

    private sealed class BeforeCommitHandler : IBeforeCommitAppEventHandler<TestEvent>
    {
        private readonly List<(string Name, int Value, IUnitOfWrite UnitOfWrite)> _calls;
        private readonly string _name;

        public BeforeCommitHandler(List<(string, int, IUnitOfWrite)> calls, string name)
        {
            _calls = calls;
            _name = name;
        }

        public ValueTask Handle(TestEvent evt, CancellationToken ct)
        {
            _calls.Add((_name, evt.Value, evt.GetUnitOfWrite()));
            return ValueTask.CompletedTask;
        }
    }

    private sealed class AfterCommitHandler : IAfterCommitAppEventHandler<TestEvent>
    {
        private readonly List<(string Name, int Value, bool HadUnitOfWrite)> _calls;
        private readonly string _name;
        private readonly bool _throws;

        public AfterCommitHandler(List<(string, int, bool)> calls, string name, bool throws = false)
        {
            _calls = calls;
            _name = name;
            _throws = throws;
        }

        public ValueTask Handle(TestEvent evt, CancellationToken ct)
        {
            bool hadUnitOfWrite;
            try
            {
                evt.GetUnitOfWrite();
                hadUnitOfWrite = true;
            }
            catch (InvalidOperationException)
            {
                hadUnitOfWrite = false;
            }
            _calls.Add((_name, evt.Value, hadUnitOfWrite));
            if (_throws)
                throw new InvalidOperationException("Handler failure.");
            return ValueTask.CompletedTask;
        }
    }

    private static EventPublisher CreatePublisher(IServiceProvider provider) =>
        new(provider, NullLogger<EventPublisher>.Instance);

    [Fact]
    public async Task PublishBeforeCommit_RunsEveryHandler_WithTheWritersUnitOfWrite()
    {
        var calls = new List<(string, int, IUnitOfWrite)>();
        var afterCalls = new List<(string, int, bool)>();
        var services = new ServiceCollection();
        services.AddScoped<IBeforeCommitAppEventHandler<TestEvent>>(_ => new BeforeCommitHandler(calls, "first"));
        services.AddScoped<IBeforeCommitAppEventHandler<TestEvent>>(_ => new BeforeCommitHandler(calls, "second"));
        services.AddScoped<IAfterCommitAppEventHandler<TestEvent>>(_ => new AfterCommitHandler(afterCalls, "after"));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var unitOfWrite = Mock.Of<IUnitOfWrite>();
        var events = new IAppEvent[] { new TestEvent(1), new OtherEvent(), new TestEvent(2) };

        await CreatePublisher(scope.ServiceProvider).PublishBeforeCommitAsync(events, unitOfWrite);

        Assert.Equal(new[] { ("first", 1), ("second", 1), ("first", 2), ("second", 2) }, calls.Select(x => (x.Item1, x.Item2)).ToArray());
        Assert.All(calls, x => Assert.Same(unitOfWrite, x.Item3));
        Assert.All(events, x => Assert.Throws<InvalidOperationException>(() => x.GetUnitOfWrite()));
        Assert.Empty(afterCalls);
    }

    [Fact]
    public async Task PublishAfterCommit_RunsOnlyAfterCommitHandlers_WithoutAUnitOfWrite()
    {
        var beforeCalls = new List<(string, int, IUnitOfWrite)>();
        var calls = new List<(string, int, bool)>();
        var services = new ServiceCollection();
        services.AddScoped<IBeforeCommitAppEventHandler<TestEvent>>(_ => new BeforeCommitHandler(beforeCalls, "before"));
        services.AddScoped<IAfterCommitAppEventHandler<TestEvent>>(_ => new AfterCommitHandler(calls, "after"));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        await CreatePublisher(scope.ServiceProvider).PublishAfterCommitAsync(new IAppEvent[] { new TestEvent(1), new OtherEvent() });

        Assert.Equal(new[] { ("after", 1, false) }, calls.ToArray());
        Assert.Empty(beforeCalls);
    }

    [Fact]
    public async Task PublishAfterCommit_AFailingHandler_IsLogged_AndTheOthersStillRun()
    {
        var calls = new List<(string, int, bool)>();
        var services = new ServiceCollection();
        services.AddScoped<IAfterCommitAppEventHandler<TestEvent>>(_ => new AfterCommitHandler(calls, "failing", throws: true));
        services.AddScoped<IAfterCommitAppEventHandler<TestEvent>>(_ => new AfterCommitHandler(calls, "next"));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        await CreatePublisher(scope.ServiceProvider).PublishAfterCommitAsync(new IAppEvent[] { new TestEvent(1), new TestEvent(2) });

        Assert.Equal(new[] { "failing", "next", "failing", "next" }, calls.Select(x => x.Item1).ToArray());
    }
}
