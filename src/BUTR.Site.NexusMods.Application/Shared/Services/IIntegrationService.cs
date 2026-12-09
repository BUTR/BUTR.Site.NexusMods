using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public sealed record IntegrationDisplayInfo(string? Name, string? ProfileUrl);

public interface IIntegrationService
{
    Task<bool> HasIntegration(IntegrationUserId integrationUserId, CancellationToken ct);

    IntegrationDisplayInfo? GetDisplayInfo(IntegrationEntity integration);

    Task<IntegrationEntity?> GetIntegration(IntegrationUserId integrationUserId, CancellationToken ct);

    Task<(IntegrationEntity?, TConfiguration?)> GetData<TConfiguration>(IntegrationUserId userId, JsonTypeInfo<TConfiguration> jsonTypeInfo, CancellationToken ct);

    /// <summary>Null when the stored blob cannot be read (it then needs a re-link or a fresh sign-in).</summary>
    TConfiguration? DecryptConfiguration<TConfiguration>(IntegrationEntity integration, JsonTypeInfo<TConfiguration> jsonTypeInfo);

    /// <summary>The stored blob protected for <paramref name="newOwner"/>; null when it cannot be read.</summary>
    byte[]? ReprotectConfiguration(IntegrationEntity integration, AppUserId newOwner);

    /// <summary>
    /// Creates the user and the identity atomically. Null when the identity already belongs to an account,
    /// including when a concurrent registration won.
    /// </summary>
    Task<AppUserEntity?> RegisterUserAsync<TConfiguration>(
        string username,
        string? email,
        IntegrationUserId integrationUserId,
        TConfiguration configuration,
        JsonTypeInfo<TConfiguration> jsonTypeInfo,
        TenantId[] ownedTenants,
        CancellationToken ct);

    Task InitializeIntegration<TConfiguration>(
        AppUserId userId,
        IntegrationUserId integrationUserId,
        TConfiguration configuration,
        JsonTypeInfo<TConfiguration> jsonTypeInfo,
        TenantId[] ownedTenants,
        CancellationToken ct);

    Task RemoveIntegration(AppUserId userId, CancellationToken ct);

    Task RecordAsync(AppUserId userId, CredentialStatus status, CancellationToken ct);

    Task UpdateConfigurationAsync<TConfiguration>(AppUserId userId, TConfiguration configuration, JsonTypeInfo<TConfiguration> jsonTypeInfo, CancellationToken ct);
}