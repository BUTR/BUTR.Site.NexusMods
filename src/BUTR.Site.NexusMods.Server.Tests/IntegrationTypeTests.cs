using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;

using System;
using System.Linq;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class IntegrationTypeTests
{
    // IsLoginCapable hardcodes which IntegrationTypes can sign in. It mirrors AuthenticationProviderType, which lives
    // in another assembly and cannot be single-sourced; adding a login provider to one enum but not the other fails
    // here.
    [Fact]
    public void IsLoginCapable_StaysInSyncWith_AuthenticationProviderType()
    {
        var authProviders = Enum.GetValues<AuthenticationProviderType>()
            .Where(x => x != AuthenticationProviderType.None)
            .Select(x => x.ToString())
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

        var loginCapable = Enum.GetValues<IntegrationType>()
            .Where(x => x.IsLoginCapable())
            .Select(x => x.ToString())
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(authProviders, loginCapable);
    }
}