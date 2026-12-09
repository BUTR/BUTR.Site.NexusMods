using BUTR.Site.NexusMods.Application.AppUser;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NodaTime.Extensions;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public class IntegrationService(
    [ServiceKey] IntegrationType serviceKey,
    IUnitOfWorkFactory unitOfWorkFactory,
    IDataProtectionProvider dataProtectionProvider,
    TimeProvider timeProvider
) : IIntegrationService
{
    private IDataProtector GetDataProtection(AppUserId userId) =>
        dataProtectionProvider.CreateProtector($"{serviceKey}:{userId}");

    private byte[] Unprotect(AppUserId userId, byte[] configurationEnc)
    {
        try
        {
            return GetDataProtection(userId).Unprotect(configurationEnc);
        }
        catch when (serviceKey != IntegrationType.Steam)
        {
            return dataProtectionProvider.CreateProtector($"{IntegrationType.Steam}:{userId}").Unprotect(configurationEnc);
        }
    }

    public IntegrationDisplayInfo? GetDisplayInfo(IntegrationEntity integration)
    {
        try
        {
            var json = Unprotect(integration.UserId, integration.ConfigurationEnc);
            var externalId = integration.IntegrationUserId.Value;
            return serviceKey switch
            {
                IntegrationType.NexusMods => BuildNexusMods(JsonSerializer.Deserialize(json, SerializerContext.Default.NexusModsConfiguration)),
                IntegrationType.Steam => BuildSteam(JsonSerializer.Deserialize(json, SerializerContext.Default.SteamConfiguration), externalId),
                IntegrationType.Discord => BuildDiscord(JsonSerializer.Deserialize(json, SerializerContext.Default.DiscordConfiguration), externalId),
                IntegrationType.GOG => BuildGOG(JsonSerializer.Deserialize(json, SerializerContext.Default.GOGConfiguration)),
                IntegrationType.GitHub => BuildGitHub(JsonSerializer.Deserialize(json, SerializerContext.Default.GitHubConfiguration)),
                _ => null,
            };
        }
        catch
        {
            return null;
        }

        static IntegrationDisplayInfo? BuildNexusMods(NexusModsConfiguration? c) => c is null ? null : new(c.Name.Value, c.ProfileUrl ?? $"https://www.nexusmods.com/users/{c.UserId.Value}");
        static IntegrationDisplayInfo? BuildSteam(SteamConfiguration? c, string externalId) => c is null ? null : new(c.Name, $"https://steamcommunity.com/profiles/{externalId}");
        static IntegrationDisplayInfo? BuildDiscord(DiscordConfiguration? c, string externalId) => c is null ? null : new(c.Name, $"https://discord.com/users/{externalId}");
        static IntegrationDisplayInfo? BuildGOG(GOGConfiguration? c) => c is null ? null : new(c.Name, $"https://www.gog.com/u/{Uri.EscapeDataString(c.Name)}");
        static IntegrationDisplayInfo? BuildGitHub(GitHubConfiguration? c) => c is null ? null : new(c.Name, string.IsNullOrEmpty(c.Login) ? null : $"https://github.com/{c.Login}");
    }

    public async Task<bool> HasIntegration(IntegrationUserId integrationUserId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        return await unitOfRead.Query<IntegrationEntity>().Where(e => e.IntegrationUserId == integrationUserId && e.IntegrationType == serviceKey).AnyAsync(ct);
    }

    public async Task<(IntegrationEntity?, TConfiguration?)> GetData<TConfiguration>(
        IntegrationUserId userId,
        JsonTypeInfo<TConfiguration> jsonTypeInfo,
        CancellationToken ct)
    {
        var integration = await GetIntegration(userId, ct);
        if (integration is null)
            return default;

        return (integration, DecryptConfiguration(integration, jsonTypeInfo));
    }

    public TConfiguration? DecryptConfiguration<TConfiguration>(IntegrationEntity integration, JsonTypeInfo<TConfiguration> jsonTypeInfo)
    {
        try
        {
            return JsonSerializer.Deserialize(Unprotect(integration.UserId, integration.ConfigurationEnc), jsonTypeInfo);
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            // Unreadable blobs (protected for another owner by an older bug) are healed by the next sign-in or re-link.
            return default;
        }
    }

    public byte[]? ReprotectConfiguration(IntegrationEntity integration, AppUserId newOwner)
    {
        try
        {
            return GetDataProtection(newOwner).Protect(Unprotect(integration.UserId, integration.ConfigurationEnc));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private byte[] Protect<TConfiguration>(AppUserId owner, TConfiguration configuration, JsonTypeInfo<TConfiguration> jsonTypeInfo) =>
        GetDataProtection(owner).Protect(JsonSerializer.SerializeToUtf8Bytes(configuration, jsonTypeInfo));

    private List<AppUserToOwnedTenantEntity> OwnedTenantRows(IntegrationUserId integrationUserId, TenantId[] ownedTenants) => ownedTenants.Select(x => new AppUserToOwnedTenantEntity
    {
        TenantId = x,
        IntegrationType = serviceKey,
        IntegrationUserId = integrationUserId,
    }).ToList();

    public async Task<AppUserEntity?> RegisterUserAsync<TConfiguration>(
        string username,
        string? email,
        IntegrationUserId integrationUserId,
        TConfiguration configuration,
        JsonTypeInfo<TConfiguration> jsonTypeInfo,
        TenantId[] ownedTenants,
        CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();
        var user = AppUserEntity.Register(now, username, email);
        var configurationEnc = Protect(user.Id, configuration, jsonTypeInfo);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var registered = false;
        try
        {
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                if (await unitOfWrite.Query<IntegrationEntity>().AnyAsync(x => x.IntegrationType == serviceKey && x.IntegrationUserId == integrationUserId, ct2))
                    return;

                unitOfWrite.Add(user);
                await unitOfWrite.SaveChangesAsync(ct2);

                // A plain insert: a concurrent registration of the same identity fails on the key and rolls its user back.
                var integration = IntegrationEntity.Create(serviceKey, integrationUserId, user.Id, configurationEnc, now);
                integration.MarkValidated(now);
                unitOfWrite.Add(integration);
                await unitOfWrite.SaveChangesAsync(ct2);

                await unitOfWrite.AddOrIgnoreRangeAsync(OwnedTenantRows(integrationUserId, ownedTenants), ct2);
                await unitOfWrite.SaveChangesAsync(ct2);

                registered = true;
            }, ct);
        }
        catch (Exception e) when (KnownExceptions.IsUniqueViolation(e))
        {
            return null;
        }

        return registered ? user : null;
    }

    public async Task InitializeIntegration<TConfiguration>(
        AppUserId userId,
        IntegrationUserId integrationUserId,
        TConfiguration configuration,
        JsonTypeInfo<TConfiguration> jsonTypeInfo,
        TenantId[] ownedTenants,
        CancellationToken ct)
    {
        var configurationEnc = Protect(userId, configuration, jsonTypeInfo);
        var name = serviceKey.DisplayName();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        try
        {
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                var now = timeProvider.GetCurrentInstant();

                var rows = await unitOfWrite.Query<IntegrationEntity>()
                    .Where(x => x.IntegrationType == serviceKey && (x.IntegrationUserId == integrationUserId || x.UserId == userId))
                    .ToListAsync(ct2);

                if (rows.FirstOrDefault(x => x.IntegrationUserId == integrationUserId) is { } existing)
                {
                    // The blob is protected for userId, so it may only land on userId's row.
                    if (existing.UserId != userId)
                        throw new ConflictException($"This {name} account is already linked to another account. Unlink it there first.");

                    existing.Relink(configurationEnc, now);
                }
                else
                {
                    if (rows.Count > 0)
                        throw new ConflictException($"A different {name} account is already linked to your account. Unlink it first.");

                    var integration = IntegrationEntity.Create(serviceKey, integrationUserId, userId, configurationEnc, now);
                    integration.MarkValidated(now);
                    unitOfWrite.Add(integration);
                }

                await unitOfWrite.SaveChangesAsync(ct2);

                await unitOfWrite.AddOrIgnoreRangeAsync(OwnedTenantRows(integrationUserId, ownedTenants), ct2);

                await unitOfWrite.BumpMetadataVersionAsync(userId, ct2);

                await unitOfWrite.SaveChangesAsync(ct2);
            }, ct);
        }
        catch (Exception e) when (KnownExceptions.IsUniqueViolation(e))
        {
            throw new ConflictException($"This {name} account was linked by another request at the same time. Refresh and try again.");
        }
    }

    public async Task<IntegrationEntity?> GetIntegration(IntegrationUserId integrationUserId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        return await unitOfRead.Query<IntegrationEntity>().Where(e => e.IntegrationUserId == integrationUserId && e.IntegrationType == serviceKey).FirstOrDefaultAsync(ct);
    }

    public async Task RemoveIntegration(AppUserId userId, CancellationToken ct)
    {
        // TenantId.None so the listing queries below span every tenant; owned listings can live in any of them and the
        // ambient tenant filter would otherwise exclude them (mirrors the detach handler).
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var allIntegrations = await unitOfWrite.Query<IntegrationEntity>()
                .Where(x => x.UserId == userId)
                .ToListAsync(ct2);

            var toRemove = allIntegrations.Where(x => x.IntegrationType == serviceKey).ToList();
            if (toRemove.Count == 0)
                return;

            // An account must keep at least one way to sign in; refuse to disconnect the last login-capable identity.
            if (serviceKey.IsLoginCapable() && !allIntegrations.Any(x => x.IntegrationType != serviceKey && x.IntegrationType.IsLoginCapable()))
                throw new InvalidInputException("Cannot disconnect the only sign-in method of this account.");

            await DissolveOrphanedModsAsync(unitOfWrite, toRemove.Select(x => x.IntegrationUserId).ToHashSet(), ct2);

            foreach (var integration in toRemove)
            {
                integration.MarkRemoved();
                unitOfWrite.Remove(integration); // Cascades the integration's listing links, role grants and owned-tenant rows.
            }

            await unitOfWrite.BumpMetadataVersionAsync(userId, ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    }

    // Ungroups the listings this integration solely owns back to scanner rows and deletes the mods left empty, so a
    // disconnect leaves no orphaned aggregates. Co-owned listings and directly shared mods are kept (ModDisconnect).
    private async Task DissolveOrphanedModsAsync(IUnitOfWrite unitOfWrite, IReadOnlySet<IntegrationUserId> departing, CancellationToken ct)
    {
        bool IsDeparting(IntegrationLinkedListingEntity il) => il.IntegrationType == serviceKey && departing.Contains(il.IntegrationUserId);

        var modIds = await (from il in unitOfWrite.Query<IntegrationLinkedListingEntity>()
                            where il.IntegrationType == serviceKey && departing.Contains(il.IntegrationUserId)
                            join l in unitOfWrite.Query<ModListingEntity>() on new { il.TenantId, il.ModProviderType, il.ProviderModId } equals new { l.TenantId, l.ModProviderType, l.ProviderModId }
                            where l.ModId != null
                            select l.ModId!.Value)
            .Distinct()
            .ToListAsync(ct);
        if (modIds.Count == 0)
            return;

        var mods = await unitOfWrite.Query<ModEntity>()
            .Include(m => m.Listings).ThenInclude(l => l.IntegrationLinks)
            .Include(m => m.LinkedUsers)
            .Where(m => modIds.Contains(m.Id))
            .ToListAsync(ct);

        var nodes = mods.Select(m => new ModDisconnect.ModNode
        {
            ModId = m.Id,
            HasDirectUserLink = m.LinkedUsers.Count > 0,
            TotalListingCount = m.Listings.Count,
            OwnedListings = m.Listings
                .Where(l => l.IntegrationLinks.Any(IsDeparting))
                .Select(l => new ModDisconnect.ListingNode
                {
                    Key = new ModDisconnect.ListingKey(l.TenantId, l.ModProviderType, l.ProviderModId),
                    CoOwned = l.IntegrationLinks.Any(il => !IsDeparting(il)),
                })
                .ToList(),
        }).ToList();

        var plan = ModDisconnect.PlanDissolution(nodes);

        var ungroupKeys = plan.ListingsToUngroup.ToHashSet();
        if (ungroupKeys.Count > 0)
        {
            foreach (var m in mods)
                foreach (var l in m.Listings.Where(l => ungroupKeys.Contains(new ModDisconnect.ListingKey(l.TenantId, l.ModProviderType, l.ProviderModId))).ToArray())
                    l.Ungroup(); // Clears ModId first; the mod's NoAction FK requires listings be detached before the mod is deleted.
        }

        var deleteIds = plan.ModsToDelete.ToHashSet();
        foreach (var m in mods.Where(m => deleteIds.Contains(m.Id)))
            unitOfWrite.Remove(m);
    }

    public async Task RecordAsync(AppUserId userId, CredentialStatus status, CancellationToken ct)
    {
        if (status == CredentialStatus.Valid)
            await MarkValidatedAsync(userId, ct);
        else if (status == CredentialStatus.Invalid)
            await MarkInvalidatedAsync(userId, ct);
    }

    private async Task MarkValidatedAsync(AppUserId userId, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var integration = await unitOfWrite.Query<IntegrationEntity>()
                .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == serviceKey, ct2);
            if (integration is null)
                return;

            integration.MarkValidated(now);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    }

    private async Task MarkInvalidatedAsync(AppUserId userId, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var integration = await unitOfWrite.Query<IntegrationEntity>()
                .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == serviceKey, ct2);
            if (integration is null)
                return;

            integration.MarkInvalidated(now);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    }

    public async Task UpdateConfigurationAsync<TConfiguration>(AppUserId userId, TConfiguration configuration, JsonTypeInfo<TConfiguration> jsonTypeInfo, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();

        var dataProtection = GetDataProtection(userId);
        var configurationEnc = dataProtection.Protect(JsonSerializer.SerializeToUtf8Bytes(configuration, jsonTypeInfo));

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var integration = await unitOfWrite.Query<IntegrationEntity>()
                .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == serviceKey, ct2);
            if (integration is null)
                return;

            integration.ConfigurationEnc = configurationEnc;
            integration.LastRefreshedAt = now;

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    }
}