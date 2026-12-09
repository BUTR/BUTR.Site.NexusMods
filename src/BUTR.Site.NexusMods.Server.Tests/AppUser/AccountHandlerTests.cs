using BUTR.Site.NexusMods.Application.AppUser.Commands.AddModuleToUser;
using BUTR.Site.NexusMods.Application.Eventing.Commands.CreateApiKey;
using BUTR.Site.NexusMods.Application.Eventing.Commands.RevokeApiKey;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

using Moq;

using NodaTime;


namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

public sealed class AccountHandlerTests
{
    private static readonly AppUserId Caller = AppUserId.From(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly Instant Now = Instant.FromUtc(2026, 1, 1, 0, 0);

    private static Mock<ICurrentUserService> CurrentUser(ApplicationRole? role = null)
    {
        var user = new Mock<ICurrentUserService>();
        user.SetupGet(x => x.UserId).Returns(Caller);
        user.SetupGet(x => x.Roles).Returns(new Dictionary<TenantId, ApplicationRole> { { TenantId.Bannerlord, role ?? ApplicationRole.User } });
        return user;
    }

    private static (Mock<IUnitOfWorkFactory> Factory, Mock<IUnitOfWrite> Write) UnitOfWork()
    {
        var write = new Mock<IUnitOfWrite>();
        write.Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, CancellationToken>((operation, ct) => operation(ct));
        var factory = new Mock<IUnitOfWorkFactory>();
        factory.Setup(x => x.CreateUnitOfWrite()).Returns(write.Object);
        factory.Setup(x => x.CreateUnitOfWrite(It.IsAny<TenantId>())).Returns(write.Object);
        return (factory, write);
    }

    private static ApiKeyEntity Key(AppUserId owner, bool revoked = false)
    {
        var key = ApiKeyEntity.Create(owner, "key", Guid.NewGuid().ToString("N"), "hash", Now);
        if (revoked)
            key.Revoke(Now);
        return key;
    }

    [Fact]
    public async Task CreateApiKey_AtTheCap_IsRejected()
    {
        var (factory, write) = UnitOfWork();
        var keys = Enumerable.Range(0, CreateApiKeyCommandHandler.MaxActiveKeys).Select(_ => Key(Caller)).ToList();
        write.Setup(x => x.Query<ApiKeyEntity>()).Returns(new AsyncQueryable<ApiKeyEntity>(keys));

        var result = await new CreateApiKeyCommandHandler(CurrentUser().Object, factory.Object, TimeProvider.System)
            .Handle(new CreateApiKeyCommand("one more"), CancellationToken.None);

        Assert.IsType<InvalidInputException>(result.Error);
        write.Verify(x => x.Add(It.IsAny<ApiKeyEntity>()), Times.Never);
    }

    [Fact]
    public async Task CreateApiKey_RevokedAndOtherUsersKeysDoNotCount()
    {
        var (factory, write) = UnitOfWork();
        var keys = Enumerable.Range(0, CreateApiKeyCommandHandler.MaxActiveKeys).Select(_ => Key(Caller, revoked: true))
            .Concat(Enumerable.Range(0, CreateApiKeyCommandHandler.MaxActiveKeys).Select(_ => Key(AppUserId.From(Guid.NewGuid()))))
            .ToList();
        write.Setup(x => x.Query<ApiKeyEntity>()).Returns(new AsyncQueryable<ApiKeyEntity>(keys));

        var result = await new CreateApiKeyCommandHandler(CurrentUser().Object, factory.Object, TimeProvider.System)
            .Handle(new CreateApiKeyCommand("fresh"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        write.Verify(x => x.Add(It.IsAny<ApiKeyEntity>()), Times.Once);
    }

    [Fact]
    public async Task RevokeApiKey_OfAnotherUser_IsNotFound()
    {
        var (factory, write) = UnitOfWork();
        var foreign = Key(AppUserId.From(Guid.NewGuid()));
        write.Setup(x => x.Query<ApiKeyEntity>()).Returns(new AsyncQueryable<ApiKeyEntity>(new[] { foreign }));

        var result = await new RevokeApiKeyCommandHandler(CurrentUser().Object, factory.Object, Mock.Of<IApiKeyAuthenticator>(), TimeProvider.System)
            .Handle(new RevokeApiKeyCommand(foreign.Id), CancellationToken.None);

        Assert.IsType<NotFoundException>(result.Error);
        Assert.Null(foreign.RevokedAt);
    }

    [Fact]
    public async Task RevokeApiKey_Own_Succeeds()
    {
        var (factory, write) = UnitOfWork();
        var own = Key(Caller);
        write.Setup(x => x.Query<ApiKeyEntity>()).Returns(new AsyncQueryable<ApiKeyEntity>(new[] { own }));

        var result = await new RevokeApiKeyCommandHandler(CurrentUser().Object, factory.Object, Mock.Of<IApiKeyAuthenticator>(), TimeProvider.System)
            .Handle(new RevokeApiKeyCommand(own.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(own.RevokedAt);
    }

    // Identical concurrent staff requests both reach the insert; insert-or-ignore makes the second a no-op instead of
    // a primary-key violation.
    [Fact]
    public async Task AddModuleToUser_InsertsOrIgnores()
    {
        var (factory, write) = UnitOfWork();
        write.Setup(x => x.Query<AppUserEntity>()).Returns(new AsyncQueryable<AppUserEntity>(new[] { AppUserEntity.Create(Caller) }));

        var tenant = new Mock<ITenantContextAccessor>();
        tenant.SetupGet(x => x.Current).Returns(TenantId.Bannerlord);
        var resolver = new Mock<IIntegrationServiceResolver>();
        resolver.Setup(x => x.ResolveAppUserIdAsync(It.IsAny<IQueryContext>(), It.IsAny<BUTR.Site.NexusMods.Application.Commands.IHasUserRef>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Caller);

        var handler = new AddModuleToUserCommandHandler(tenant.Object, CurrentUser(ApplicationRole.Moderator).Object, factory.Object, resolver.Object, TimeProvider.System);
        var command = new AddModuleToUserCommand(IntegrationType.NexusMods, "42", ModuleId.From("Bannerlord.Harmony"));

        Assert.True((await handler.Handle(command, CancellationToken.None)).IsSuccess);
        Assert.True((await handler.Handle(command, CancellationToken.None)).IsSuccess);

        write.Verify(x => x.AddOrIgnoreAsync(It.Is<AppUserLinkedModuleEntity>(l => l.UserId == Caller && l.LinkType == AppUserToModuleLinkType.ByStaff), It.IsAny<CancellationToken>()), Times.Exactly(2));
        write.Verify(x => x.Add(It.IsAny<AppUserLinkedModuleEntity>()), Times.Never);
    }
}
