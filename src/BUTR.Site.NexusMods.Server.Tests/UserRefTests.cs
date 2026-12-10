using BUTR.Site.NexusMods.Application;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class UserRefTests
{
    [Fact]
    public void From_None_YieldsSite()
    {
        var guid = Guid.NewGuid();

        var site = Assert.IsType<UserRef.Site>(UserRef.From(IntegrationType.None, guid.ToString()));

        Assert.Equal(AppUserId.From(guid), site.Id);
    }

    [Theory]
    [InlineData(IntegrationType.NexusMods)]
    [InlineData(IntegrationType.Steam)]
    [InlineData(IntegrationType.GitHub)]
    public void From_Integration_YieldsIntegration(IntegrationType type)
    {
        var integration = Assert.IsType<UserRef.Integration>(UserRef.From(type, "abc-123"));

        Assert.Equal(type, integration.Type);
        Assert.Equal(IntegrationUserId.From("abc-123"), integration.UserId);
    }
}