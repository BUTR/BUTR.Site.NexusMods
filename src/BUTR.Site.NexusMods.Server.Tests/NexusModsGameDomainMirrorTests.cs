using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Linq;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class NexusModsGameDomainMirrorTests
{
    // NexusModsGameDomain.Values must mirror the enabled TenantId.Values: a live tenant with no corresponding game
    // domain (or a game domain with no live tenant) silently breaks URL attribution and domain/tenant lookups.
    [Fact]
    public void GameDomainValues_MirrorEnabledTenants()
    {
        var fromTenants = TenantId.Values
            .Select(x => x.ToGameDomain())
            .OrderBy(x => x.Value, StringComparer.Ordinal)
            .ToArray();

        var gameDomains = NexusModsGameDomain.Values
            .OrderBy(x => x.Value, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(fromTenants, gameDomains);
    }

    [Fact]
    public void EveryGameDomain_RoundTripsToAnEnabledTenant()
    {
        foreach (var domain in NexusModsGameDomain.Values)
        {
            var tenant = domain.ToTenant();
            Assert.Contains(tenant, TenantId.Values);
            Assert.Equal(domain, tenant.ToGameDomain());
        }
    }
}