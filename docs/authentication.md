# Authentication, authorization, and linked accounts

The site maintains its own user accounts. Users sign in with a Nexus Mods or Steam identity and receive an opaque session token. Accounts can also link Discord, GitHub, and GOG identities, though those providers cannot be used to sign in. Administrators grant staff roles per tenant to individual sign-in identities, and the server computes an account's effective role whenever it issues a token.

## Contents

- [Where the code lives](#where-the-code-lives)
- [The session token](#the-session-token)
- [Authentication schemes](#authentication-schemes)
- [How a request becomes an AppIdentity](#how-a-request-becomes-an-appidentity)
- [Authorization attributes and role checks](#authorization-attributes-and-role-checks)
- [The role model](#the-role-model)
- [MetadataVersion, TokenGeneration, and sign-out](#metadataversion-tokengeneration-and-sign-out)
- [Sign-in flows](#sign-in-flows)
- [Email confirmation](#email-confirmation)
- [Linked accounts](#linked-accounts)
- [Discord linked roles](#discord-linked-roles)
- [Endpoint inventory](#endpoint-inventory)
- [AppUser commands and queries](#appuser-commands-and-queries)
- [Security behavior](#security-behavior)
- [Frontend session handling](#frontend-session-handling)

## Where the code lives

| Area | Location | Contents |
|---|---|---|
| Claim and scheme constants | [BUTR.Site.NexusMods.Authentication](../src/BUTR.Site.NexusMods.Authentication) | `AppClaimTypes`, `AppIdentity`, `AppAuthenticationDefaults`, `ApiKeyAuthenticationDefaults`, `AuthenticationProviderType`, `ClaimsPrincipalExtensions` |
| Request authentication | [Server/Authentication](../src/BUTR.Site.NexusMods.Server/Authentication) | `AppAuthHandler`, `ApiKeyAuthHandler`, `AppClaimsFactory`, `TenantClaimsFromJwt`, `AppAuthorizationAttribute.cs` |
| Wiring | [Program.cs](../src/BUTR.Site.NexusMods.Server/Program.cs) | Schemes, policy, Data Protection, middleware order |
| Tenant gate | [Server/Tenant](../src/BUTR.Site.NexusMods.Server/Tenant) | `TenantMiddleware`, `TenantAccessMiddleware` |
| Token model and issuance | [Application/Authentication](../src/BUTR.Site.NexusMods.Application/Authentication) | `TokenGenerator`, `AppTokenData`, `UserTypedMetadata`, `MetadataExtensions`, `AppTokenDefaults` |
| Accounts and roles | [Application/AppUser](../src/BUTR.Site.NexusMods.Application/AppUser) | `UserInfoProvider`, `EffectiveRoleQueries`, `RoleGrantService`, `AccountMergeService`, sign-out and profile commands |
| Nexus Mods sign-in | [Application/NexusMods](../src/BUTR.Site.NexusMods.Application/NexusMods) | API key and OAuth2 commands |
| Linked providers | [Application/Discord](../src/BUTR.Site.NexusMods.Application/Discord), [GitHub](../src/BUTR.Site.NexusMods.Application/GitHub), [GOG](../src/BUTR.Site.NexusMods.Application/GOG), [Steam](../src/BUTR.Site.NexusMods.Application/Steam) | OAuth and OpenID clients, link commands |
| Shared link logic | [Application/Shared](../src/BUTR.Site.NexusMods.Application/Shared) | `IntegrationService`, `OAuthLinkCommandHandlerBase`, `RemoveIntegrationCommandHandlerBase` |

The domain entities are `AppUserEntity`, `IntegrationEntity`, `AppUserRoleGrantEntity`, and `AppUserRevokedTokenEntity` in [Domain/Entities](../src/BUTR.Site.NexusMods.Domain/Entities). See [domain.md](domain.md) for the broader domain model.

## The session token

Session tokens are not JWTs. [TokenGenerator](../src/BUTR.Site.NexusMods.Application/Authentication/Services/TokenGenerator.cs) serializes an `AppTokenData` record to JSON and protects it with a time-limited ASP.NET Core Data Protection protector using purpose `BUTR.NexusMods.AuthToken.v1`, which embeds the expiration inside the protected payload. Despite its name, `TenantClaimsFromJwt` operates on this opaque token format rather than a JWT.

`Program.cs` sets the Data Protection application name to `BUTR.Site.NexusMods` and persists the key ring to the database via `PersistKeysToDbContext<BaseAppDbContext>`, allowing all server instances sharing the database to unprotect each other's tokens.

`AppTokenData` contains the following fields:

| Field | Meaning |
|---|---|
| `UserId` | Site account ID (`AppUserId`, a GUID) |
| `Name`, `AvatarUrl` | Display name and avatar from the sign-in provider |
| `ProviderType` | `AuthenticationProviderType`: `NexusMods` or `Steam` |
| `Metadata` | String dictionary, detailed below |
| `TokenUid` | GUID identifying this session; revoked on sign-out and preserved across re-mints |

[UserInfoProvider.GetUserInfo](../src/BUTR.Site.NexusMods.Application/AppUser/Services/UserInfoProvider.cs) populates the `Metadata` dictionary from the database with three keys:

| Key | Value |
|---|---|
| `UserTypedMetadata` | JSON of `UserTypedMetadata`: `Username`, `Email`, `EmailConfirmed`, `Roles` (tenant to role), and `ConnectedIntegrations` (type, external ID, owned tenants) |
| `MetadataVersion` | Account's `metadata_version` at issue time |
| `TokenGeneration` | Account's `token_generation` at issue time |

[MetadataExtensions](../src/BUTR.Site.NexusMods.Application/Authentication/Extensions/MetadataExtensions.cs) reads these values back from the dictionary, providing helpers such as `GetRoles()`, `IsSuperAdmin()`, `GetSteamId()`, and `GetAvailableTenants()`.

[AppTokenDefaults.Lifetime](../src/BUTR.Site.NexusMods.Application/Authentication/AppTokenDefaults.cs) is one day, with no sliding expiration. Re-minting preserves the original expiration time, so users must sign in again after one day.

## Authentication schemes

`Program.cs` registers three authentication schemes:

| Scheme | Handler | Credential |
|---|---|---|
| `AppOrApiKey` (default) | Policy scheme | Forwards to `ApiKey` when `ApiKeyAuthHandler.IsPresent` detects a key; otherwise forwards to `Bearer` |
| `Bearer` | [AppAuthHandler](../src/BUTR.Site.NexusMods.Server/Authentication/AppAuthHandler.cs) | `Authorization: Bearer <session token>` |
| `ApiKey` | [ApiKeyAuthHandler](../src/BUTR.Site.NexusMods.Server/Authentication/ApiKeyAuthHandler.cs) | `X-Api-Key: <key>` or `Authorization: ApiKey <key>` |

Using `AppOrApiKey` as the default scheme ensures that both session and API-key callers are authenticated during `UseAuthentication`. If `Bearer` were the default, API-key callers would reach `TenantAccessMiddleware` as anonymous users.

`ApiKeyAuthHandler` resolves the key owner through `IApiKeyAuthenticator`, loads the owner's metadata via `IUserInfoProvider`, and builds the same claim set as a session token, except with `TokenUid` set to `Guid.Empty` and no provider type. See [eventing-and-jobs.md](eventing-and-jobs.md) and [server-api.md](server-api.md) for API key creation and usage.

## How a request becomes an AppIdentity

`Program.cs` registers middleware in the following order: CORS (when enabled), response caching, `TenantMiddleware`, `UseAuthentication`, `UseRateLimiter`, `TenantAccessMiddleware`, and `UseAuthorization`.

1. `TenantMiddleware` inspects the endpoint's `[TenantRequired]` or `[TenantNone]` attribute. For `[TenantRequired]`, it reads the `Tenant` header and rejects missing or unknown tenants with `400`. For `[TenantNone]`, it sets `TenantId.None`.
2. `AppAuthHandler` extracts and unprotects the bearer token. Unprotection failures or malformed JSON fail authentication; in development, the handler includes the exception details.
3. The handler loads the account's token state (`MetadataVersion`, `TokenGeneration`, and the UIDs of non-expired revoked tokens). `UserTokenStateCache` caches this state in memory for 10 minutes per user.
4. If the account row is missing (due to deletion or an account merge), authentication fails with `"Account no longer exists"`.
5. If the token's `TokenGeneration` is lower than the account's or its `TokenUid` appears in the revoked set, authentication fails with `"Token is revoked"`.
6. If the token's `MetadataVersion` matches the account's, the handler constructs the principal directly from the token.
7. If `MetadataVersion` differs, the handler reloads metadata from the database rather than falling back to the stale token claims. It re-mints the token via `RegenerateTokenAsync`, returns it in the `Authentication-Refresh` response header, and exposes that header through `Access-Control-Expose-Headers`.
8. [AppClaimsFactory](../src/BUTR.Site.NexusMods.Server/Authentication/AppClaimsFactory.cs) builds an `AppIdentity` with `App.UserId`, `App.Name`, `App.AuthenticationProvider`, `App.AvatarUrl`, `App.Metadata` (the dictionary serialized as JSON), and `App.TokenUid`.
9. [TenantClaimsFromJwt](../src/BUTR.Site.NexusMods.Server/Authentication/TenantClaimsFromJwt.cs), an `IClaimsTransformation`, adds `App.TenantId` for the current tenant and `App.TenantRole` (`administrator` for a super administrator, otherwise the account's role for that tenant, or `user` if none is granted). Because claims transformations can run more than once per request, it operates on a cloned principal.
10. `TenantAccessMiddleware` returns `403` when the tenant is known, not public, and the caller does not hold a staff role for that tenant.

Token refresh happens inside `AppAuthHandler` rather than separate middleware because ASP.NET Core authorization re-authenticates every scheme on an endpoint and replaces `HttpContext.User` with the handler's result.

```mermaid
sequenceDiagram
    participant C as Browser
    participant H as AppAuthHandler
    participant S as UserTokenStateCache
    participant DB as PostgreSQL
    participant T as TokenGenerator
    C->>H: Authorization: Bearer token
    H->>H: Unprotect (purpose BUTR.NexusMods.AuthToken.v1)
    H->>S: TryGet(userId)
    alt cache miss
        H->>DB: metadata_version, token_generation, revoked uids
        H->>S: Set (10 min)
    end
    alt generation lower or uid revoked
        H-->>C: 401
    else MetadataVersion matches
        H-->>C: claims from the token
    else MetadataVersion differs
        H->>DB: UserInfoProvider.GetUserInfo
        H->>T: RegenerateTokenAsync(same uid, same expiry)
        H-->>C: response + Authentication-Refresh: Bearer new-token
    end
```

`AppIdentity` uses `App.Name` as its name claim type and `App.TenantRole` as its role claim type. `ClaimsPrincipalExtensions` provides typed accessors such as `GetUserId()`, `GetTenantRole()`, and `GetTokenUid()`. Application handlers access the caller through `ICurrentUserService`, implemented on the server by [CurrentUserService](../src/BUTR.Site.NexusMods.Server/Services/CurrentUserService.cs).

## Authorization attributes and role checks

[AppAuthorizationAttribute.cs](../src/BUTR.Site.NexusMods.Server/Authentication/AppAuthorizationAttribute.cs) defines three subclasses of `AuthorizeAttribute`:

| Attribute | Schemes | Use |
|---|---|---|
| `AppAuthorization` | `Bearer` and `ApiKey` | Standard REST surface; machine keys can read crash reports and resolve groups |
| `AppBearerOnlyAuthorization` | `Bearer`, plus policy `AppBearerOnly` | API key management, role management, job control, identity changes, and session changes |
| `AppApiKeyOnlyAuthorization` | `ApiKey` | Automation-only surfaces (no controller currently uses it) |

The `AppBearerOnly` policy requires every authenticated identity on the principal to have authentication type `AppAuthHandler`. This closes two gaps:

- ASP.NET Core unions schemes across stacked `[Authorize]` attributes, so a method under a class-level `[AppAuthorization]` would otherwise still accept API keys.
- When a request carries both a session token and an API key, the merged principal resolves to the key's owner; a session token alone must not grant bearer-only access on behalf of that owner.

None of these attributes checks roles on its own. Role restrictions use the inherited `Roles` property (for example, `[AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator)]`), which ASP.NET Core matches against the current request's `App.TenantRole` claim.

Role matching is exact rather than hierarchical. Endpoints accessible to moderators explicitly list both roles (`Roles = "administrator,moderator"`), and super administrators always evaluate as `administrator`.

| Role check | Endpoints |
|---|---|
| `administrator`, bearer only | `RoleManagerController`, `NexusModsUserToRoleController`, `QuartzController`, `QuartzJobController` |
| `administrator` or `moderator` | `LinkManagerController`, `ModToModuleController`, `NexusModsUserToModuleController` |

## The role model

`ApplicationRole` in [Domain.Primitives](../src/BUTR.Site.NexusMods.Domain.Primitives/ApplicationRole.cs) is a Vogen string value with five defined roles ordered by `Precedence`:

| Role | Value | Precedence | `IsStaff()` |
|---|---|---|---|
| `Anonymous` | `anonymous` | 0 | No |
| `User` | `user` | 1 | No |
| `Moderator` | `moderator` | 2 | Yes |
| `Administrator` | `administrator` | 3 | Yes |
| `SuperAdministrator` | `superadministrator` | 4 | Yes |

### Grants live on the sign-in identity

Staff roles are stored exclusively in `user.user_role_grant` ([AppUserRoleGrantEntityConfiguration](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations/AppUserRoleGrantEntityConfiguration.cs)), keyed by `(tenant, integration_type, integration_id, role)`. Grants reference an integration identity rather than a site account, with a cascading foreign key to `user.integration`.

Because an account is an aggregate of identities, binding grants to the identity means that detaching or merging an identity moves its grants automatically with no manual copying, and disconnecting an identity deletes its grants via cascade. `RoleGrantService.GrantAsync` only accepts identities where `IntegrationType.IsLoginCapable()` is true (Nexus Mods and Steam).

### Computing effective roles on the fly

Effective roles are not persisted in a database column. [EffectiveRoleQueries](../src/BUTR.Site.NexusMods.Application/AppUser/EffectiveRoleQueries.cs) joins `user.user_role_grant` against the account's current integrations, groups by tenant, and takes `MAX` over a SQL `CASE` expression mapping each role to its numeric precedence. `ApplicationRole.FromPrecedence` converts the result back to an `ApplicationRole`. The SQL `CASE` mapping must remain in sync with `ApplicationRole.Precedence`.

`UserInfoProvider.GetUserInfo` runs this query whenever it builds token metadata and writes the result into `UserTypedMetadata.Roles`.

### The SuperAdministrator flag

`SuperAdministrator` is not stored as a role grant; it is the boolean column `is_super_admin` on `user.user` (`AppUserEntity.IsSuperAdmin`). When enabled, `GetUserInfo` records `SuperAdministrator` under `TenantId.None` in `Roles`, which `MetadataExtensions.IsSuperAdmin()` checks.

This flag has the following effects:

- `TenantClaimsFromJwt` assigns the `administrator` tenant role in every tenant.
- `CurrentUserService.Roles` returns `Administrator` for every tenant in `TenantId.Values`.
- `GetAvailableTenants()` includes all tenants, even non-public ones.
- `ProfileModel.IsSuperAdmin` is true, and `ProfileModel.Roles` omits the `TenantId.None` entry.
- `QuartzController` allows listing and controlling jobs in the global group only for super administrators.

The property setter is private and no application code path modifies it. Operators set `is_super_admin` directly in the database, and live tokens pick up the change only after `metadata_version` is incremented for that account.

### Grant and revoke rules

`RoleManagerController` (`api/v1/role-manager`) requires a bearer session, the `administrator` role, and a `Tenant` header:

| Method and path | Handler | Purpose |
|---|---|---|
| `GET directory?search=&scope=` | `GetUserDirectoryQuery` | Search accounts by site ID, external ID, or provider username; returns up to 20 results with effective roles in the tenant |
| `GET grants` | `GetRoleGrantsQuery` | List grants in the tenant with grantee, granter, and timestamp |
| `POST grants` | `SetUserRoleCommand` | Grant a role to one identity of an account |
| `DELETE grants` | `RemoveUserRoleCommand` | Revoke one role (or all roles when `Role` is null) from one identity |
| `POST send-test-email` | `SendTestEmailCommand` | Send a test email |

`NexusModsUserToRoleController` (`PATCH` and `DELETE api/v1/nexus-mods-user-to-role`) dispatches the same grant and revoke commands.

[RoleGrantService](../src/BUTR.Site.NexusMods.Application/AppUser/Services/RoleGrantService.cs) enforces these rules:

- Only `moderator` and `administrator` can be granted (`SetUserRoleCommandValidator` enforces this as well).
- A caller cannot grant a role with higher precedence than their own role in the tenant.
- A caller cannot revoke roles from an account whose effective role in the tenant outranks their own.
- The target account must own an identity of the specified type.
- Every grant or revocation increments the target account's `MetadataVersion` in the same transaction.

Granting a role raises `RoleGrantedEvent`, whose handler (`RoleGrantedEventHandler`) queues a `RoleGranted` notification to the account before commit.

## MetadataVersion, TokenGeneration, and sign-out

`AppUserEntity` maintains two invalidation counters:

- `MetadataVersion` tracks changes to token-embedded account data: integrations, roles, owned tenants, username, email, and email-confirmation status. Any write modifying these values must increment the account's `MetadataVersion` in the same unit of work via `AppUserEntity.BumpMetadataVersion()` or `IUnitOfWrite.BumpMetadataVersionAsync(userId)`; otherwise live tokens retain stale values until expiry.
- `TokenGeneration` is the hard-revocation counter. Calling `RevokeAllTokens()` increments it and immediately invalidates all previously issued tokens.

The following code paths increment `MetadataVersion`:

| Code path | Account bumped |
|---|---|
| `IntegrationService.InitializeIntegration` (link, re-link, register) | The owner |
| `IntegrationService.RemoveIntegration` (disconnect) | The owner |
| `RoleGrantService.GrantAsync` and `RevokeAsync` | The grantee |
| `ConfirmEmailCommandHandler` | The account |
| `UpdateUserProfileCommandHandler` (when username or email changes) | The account |
| `DetachIntegrationCommandHandler` | The account losing the identity |
| `AccountMergeService.MergeAsync` | The target account |

Both `BumpMetadataVersion()` and `RevokeAllTokens()` raise `UserTokenStateChangedEvent`. `UserTokenStateChangedEventHandler` runs after commit to evict the user's entry from the in-process `IMemoryCache`. Running after commit ensures a concurrent request cannot repopulate the cache from pre-commit data. See [persistence.md](persistence.md) for details on before-commit and after-commit event handlers.

### Sign-out

`AuthenticationController` (`api/v1/authentication`) exposes two bearer-only endpoints:

| Endpoint | Handler | Effect |
|---|---|---|
| `POST logout` | `LogoutCommandHandler` | Inserts a `user.revoked_token` row for the current `TokenUid` with `date_of_expiry` = now + 1 day, and deletes the user's expired rows |
| `POST logout-everywhere` | `LogoutEverywhereCommandHandler` | Calls `RevokeAllTokens()` on the account |

Because no token can outlive its issue time plus `Lifetime`, revoked-token rows only need to be retained for one day. Re-minted tokens preserve their original `TokenUid`, so signing out also revokes any refreshed copies of that session.

## Sign-in flows

Only Nexus Mods and Steam identities can sign in, as defined by `IntegrationTypeExtensions.IsLoginCapable()`. Every successful sign-in ends in `UserInfoProvider.IssueTokenResponseAsync`, which loads user metadata, generates a token, and returns a `TokenResponse` containing the token and a `ProfileModel`.

All sign-in and registration endpoints are `[AllowAnonymous]`, `[TenantNone]`, and protected by the `authentication` rate-limit policy.

### Nexus Mods

[NexusModsController](../src/BUTR.Site.NexusMods.Server/Controllers/NexusModsController.cs) (`api/v1/nexus-mods`) exposes three sign-in endpoints:

| Endpoint | Handler | Behavior |
|---|---|---|
| `POST register-via-api-key` | `RegisterViaApiKeyCommandHandler` | Validates the key with Nexus Mods, fails if the Nexus Mods user is already linked, creates the account, stores the key in an encrypted integration, and issues a token |
| `POST authenticate-via-api-key` | `AuthenticateViaApiKeyCommandHandler` | Validates the key, looks up the integration (returning `404` `"Please register"` if absent), and issues a token |
| `GET o-auth-url`, then `POST authenticate-via-o-auth-2?code=&state=` | `GetNexusModsOAuthUrlQueryHandler`, `AuthenticateViaOAuth2CommandHandler` | OAuth2 with PKCE (`S256`, scope `openid profile email`); signs into an existing integration and stores the new access and refresh tokens |

`NexusModsOAuthState` caches the PKCE verifier in memory under the OAuth `state` for 10 minutes and removes it on first use via `Take`. Keeping the verifier server-side ensures a stolen authorization code cannot be redeemed without the flow's `state`. The OAuth2 endpoint only signs in existing accounts and has no registration path.

The frontend signs in through the Nexus Mods SSO WebSocket in [flows.ts](../src/frontend/src/lib/auth/flows.ts): the browser connects to `wss://sso.nexusmods.com`, opens the authorize page, receives an API key, and calls `authenticate-via-api-key`. On `404`, it offers registration via `register-via-api-key`. Outside the generated API client, the frontend does not call the OAuth2 endpoints.

```mermaid
sequenceDiagram
    participant B as Browser
    participant SSO as sso.nexusmods.com
    participant API as NexusModsController
    participant NM as Nexus Mods API
    B->>SSO: WebSocket, protocol 2
    SSO-->>B: connection_token
    B->>B: open nexusmods.com/sso authorize page
    SSO-->>B: api_key
    B->>API: POST authenticate-via-api-key
    API->>NM: ValidateAPIKeyAsync
    alt identity not linked
        API-->>B: 404 Please register
        B->>API: POST register-via-api-key (key, optional email)
        API->>API: RegisterUserAsync + InitializeIntegration
    end
    API-->>B: TokenResponse (token, profile)
```

### Steam OpenID

[SteamController](../src/BUTR.Site.NexusMods.Server/Controllers/SteamController.cs) (`api/v1/steam`) uses OpenID 2.0. `GET open-id-url` returns the Steam login URL built by [SteamOpenId](../src/BUTR.Site.NexusMods.Application/Steam/SteamOpenId.cs) from the `SteamAPI` options `RedirectUri` and `Realm`. Steam redirects the browser to `/steam-openid-callback` with `openid.*` query parameters, which the frontend posts back as `Queries`.

[SteamOwnershipService](../src/BUTR.Site.NexusMods.Application/Steam/Services/SteamOwnershipService.cs) verifies the OpenID assertion in two steps:

1. `ValidateAssertion` checks the assertion fields locally:
   - `openid.mode` is `id_res` and `op_endpoint` matches the Steam endpoint.
   - `claimed_id` equals `identity` and matches `https://steamcommunity.com/openid/id/<17 digits>`.
   - `openid.signed` includes `op_endpoint`, `claimed_id`, `identity`, `return_to`, and `response_nonce`.
   - The path of `return_to` matches the configured `RedirectUri` path, binding the assertion to this site.
2. `ConfirmWithSteamAsync` posts the parameters back to Steam with `openid.mode=check_authentication` and accepts only `is_valid:true`.

Because Steam consumes the assertion's nonce in step 2, a second verification of the same assertion will fail. When `authenticate-via-open-id` finds no existing account, it returns `404` along with a single-use registration ticket from `SteamRegistrationTicketStore` (32 random bytes encoded as Base64Url, cached in memory for 15 minutes). `register-via-open-id` redeems that ticket instead of re-verifying the OpenID assertion.

```mermaid
sequenceDiagram
    participant B as Browser
    participant API as SteamController
    participant ST as steamcommunity.com
    B->>API: GET open-id-url
    API-->>B: Steam login URL
    B->>ST: sign in
    ST-->>B: redirect to /steam-openid-callback?openid.*
    B->>API: POST authenticate-via-open-id {queries}
    API->>API: ValidateAssertion
    API->>ST: check_authentication
    ST-->>API: is_valid:true
    alt integration exists
        API-->>B: TokenResponse
    else no account
        API-->>B: 404 + registrationTicket
        B->>API: POST register-via-open-id {queries, email, registrationTicket}
        API->>API: Consume ticket, RegisterUserAsync, GetOwnedTenantsAsync, InitializeIntegration
        API-->>B: TokenResponse
    end
```

During registration and account linking, `GetOwnedTenantsAsync` queries the Steam API for which tenant games the user owns and records them as the integration's owned tenants. See [mods-and-providers.md](mods-and-providers.md) for other Steam features.

## Email confirmation

Email addresses are optional. `AppUserEntity.ChangeEmail` stores the address, clears `EmailConfirmed`, generates a 20-random-byte token encoded in Crockford Base32, and raises `EmailConfirmationRequestedEvent`. The before-commit handler writes a row to the email confirmation outbox, and the global `EmailConfirmationDeliveryJob` runs every minute to dispatch one email per user via `DeliverPendingEmailConfirmationsCommand`. See [eventing-and-jobs.md](eventing-and-jobs.md) for outbox job details.

| Endpoint (`api/v1/app-user`) | Access | Handler |
|---|---|---|
| `POST confirm-email` | Anonymous, rate-limited | `ConfirmEmailCommandHandler`: looks up the user by token, verifies the token with an ordinal comparison and a 1-day maximum age, sets `EmailConfirmed`, and bumps `MetadataVersion` |
| `POST resend-email-confirmation` | Signed in, rate-limited | `ResendEmailConfirmationCommandHandler`: generates a fresh token and resets the send timestamp |
| `POST update-profile` | Bearer only | `UpdateUserProfileCommandHandler`: updates username or email; changing the email starts a new confirmation flow |

## Linked accounts

### Storage

Each linked identity is stored as a row in `user.integration`, keyed by `(integration_type, integration_id)`. A unique index on `(user_id, integration_type)` limits each account to at most one identity per provider. Provider configuration, including OAuth access tokens, refresh tokens, and the Nexus Mods API key, is stored encrypted in `configuration_enc`.

[IntegrationService](../src/BUTR.Site.NexusMods.Application/Shared/Services/IntegrationService.cs) encrypts provider configuration with a Data Protection protector scoped to purpose `"{IntegrationType}:{userId}"`, registered per provider via `[FromKeyedServices(IntegrationType.X)]`. When an account merge or detach transfers an identity to a different account, its encrypted blob remains protected under the original owner's purpose and can no longer be decrypted; the health sweep classifies these entries as transient.

Each row also records `last_validated_at`, `invalidated_at`, and `reauth_notified_at`, which the daily `IntegrationHealthJob` maintains. See [eventing-and-jobs.md](eventing-and-jobs.md) for how that job works.

### Link flow for Discord, GitHub, and GOG

All three providers share [OAuthLinkCommandHandlerBase](../src/BUTR.Site.NexusMods.Application/Shared/Commands/OAuthLinkCommandHandlerBase.cs):

1. The provider handler exchanges the authorization code for tokens and fetches the provider profile.
2. `AccountMergeService.TryResolveConflictAsync` checks whether another account already owns the identity.
3. `IntegrationService.InitializeIntegration` upserts the encrypted row, clears `invalidated_at`, and bumps `MetadataVersion`.
4. An optional `OnLinkedAsync` hook runs (Discord uses this to push linked-role metadata).

| Provider | URL endpoint | OAuth details | Stored configuration |
|---|---|---|---|
| Discord | `GET api/v1/discord/o-auth-url` | Scope `role_connections.write identify`, `prompt=consent`, random `state` | Name, access token, refresh token, expiry |
| GitHub | `GET api/v1/git-hub/o-auth-url` | Random `state` | Name, login, access and refresh tokens with expiry times |
| GOG | `GET api/v1/gog/o-auth-url` | Fixed client and redirect constants in `GOGAuthClient`; redirects to GOG's own embed page, so users paste the final URL back into the site (no `state`) | Name, access token, refresh token, expiry |

The server does not store the `state` value for Discord or GitHub; the frontend saves it in `localStorage` and validates it in `completeProviderLink` before calling `AddLink`.

Each provider exposes `POST api/v1/{provider}` (body `{ code, merge }`) to link, `DELETE api/v1/{provider}` to disconnect, and `GET api/v1/{provider}/user-info`. Linking and disconnecting are bearer only.

### Steam link

Because Steam OpenID lacks a `state` parameter, linking Steam must prove that the same account initiated and completed the round trip. `GET api/v1/steam/open-id-link-url` requests a nonce bound to the caller from `SteamLinkNonceStore` and embeds it in `return_to` as the `link` query parameter, which Steam signs.

`POST api/v1/steam/add-link` calls `ConfirmLinkIdentityAsync`, which removes the nonce from the store before comparing the bound user ID against the caller so another account cannot replay it. Link nonces expire after 10 minutes.

### Conflicts and account merge

[AccountMergeService.TryResolveConflictAsync](../src/BUTR.Site.NexusMods.Application/AppUser/Services/AccountMergeService.cs) handles linking an identity that already belongs to another account:

- **Discord, GitHub, and GOG**: These identities never move between accounts and always fail with `"already linked to another account"`. Because they cannot sign in, they do not prove ownership of the existing account, so transferring them could allow a compromised link to take over another account and its roles.
- **Nexus Mods and Steam**: These identities prove ownership of the other account. With `merge = false`, the call returns `LinkIntegrationResultModel.MergeRequired` containing an `AccountMergeConflictModel` that summarizes the other account's integrations, listing count, mod and module grants, and roles. `CanMerge` is false if both accounts already hold an identity of the same type.
- **Merge tickets**: When `CanMerge` is true, the conflict model includes a `MergeTicket` issued by `AccountMergeTicketStore` (32 random bytes, 5-minute lifetime, single use, and bound to the caller).

The frontend always sends `merge: false` initially. To confirm a merge, it submits the ticket to `POST api/v1/user/integrations/merge`. `MergeAccountCommandHandler` consumes the ticket, verifies that the identity still belongs to the source account, and invokes `MergeAsync`.

`MergeAsync` runs in a single transaction: it moves integrations, mod links, module links, crash report feedback, saved views, and fingerprints to the target account. Role grants require no separate update because they move with their identities. It then calls `RevokeAllTokens()` on the source account, deletes the source account, and bumps the target account's `MetadataVersion`.

### Detach and disconnect

`UserIntegrationsController` (`api/v1/user/integrations`) separates detaching from disconnecting:

| Operation | Endpoint | Effect on the identity | Effect on grants |
|---|---|---|---|
| Detach | `POST {type}/detach` (bearer only), preview `GET {type}/detach-preview` | Moves the identity to a new account, copying the unconfirmed email along with feedback, fingerprints, saved views, notification preferences, and webhooks | Grants move with the identity |
| Disconnect | `DELETE api/v1/{provider}`, preview `GET {type}/remove-preview` | Deletes the identity and dissolves mods owned exclusively by it | Cascade delete removes the grants |

Both operations refuse to remove an account's last sign-in identity, returning `"Cannot detach the only sign-in method of this account"` or `"Cannot disconnect the only sign-in method of this account"`.

## Discord linked roles

Discord can award server roles based on application metadata attached to a user's connection. At startup, `DiscordLinkedRolesService` sends `SetDiscordGlobalMetadataCommand`, registering four metadata fields with Discord via the bot token: mod author, moderator, administrator, and linked mod count.

Three code paths push per-user metadata via `PUT users/@me/applications/{ClientId}/role-connection`:

| Trigger | Handler | Values |
|---|---|---|
| Link Discord | `AddDiscordToUserCommandHandler.OnLinkedAsync` | Mod author `1`, moderator and administrator derived from highest role, linked mod count |
| `PATCH api/v1/discord/metadata` | `UpdateDiscordMetadataCommandHandler` | Same values, recomputed on demand |
| Disconnect Discord | `RemoveDiscordFromUserCommandHandler.OnBeforeRemoveAsync` | All zeros |

`HighestRole()` in `CurrentUserServiceExtensions` selects the highest role across all tenants. The moderator flag is `1` only when that role is exactly `moderator`; the administrator flag is `1` for `administrator` and above.

On the frontend, `/discord-linked-role`, `/github-linked-role`, `/gog-linked-role`, and `/steam-linked-role` render `LinkedRoleScreen` (Discord's Linked Roles verification URL points to `/discord-linked-role`). The screen redirects unauthenticated users to `/login` and starts the provider link in the same tab once signed in. The OAuth/OpenID callback routes (`/discord-oauth-callback`, `/github-oauth-callback`, and `/steam-openid-callback`) render `IntegrationCallbackScreen`; on the Steam callback route, unauthenticated users sign in via `authenticate-via-open-id` while authenticated users link via `add-link`.

## Endpoint inventory

All endpoints below are prefixed with `/api/v1/`. `GET app-user/profile` builds `ProfileModel` directly from the current token's claims rather than querying the database. See [server-api.md](server-api.md) for general API conventions.

| Endpoint | Auth | Rate-limited | Tenant |
|---|---|---|---|
| `POST nexus-mods/register-via-api-key` | Anonymous | Yes | None |
| `POST nexus-mods/authenticate-via-api-key` | Anonymous | Yes | None |
| `GET nexus-mods/o-auth-url` | Anonymous | No | None |
| `POST nexus-mods/authenticate-via-o-auth-2` | Anonymous | Yes | None |
| `GET nexus-mods/user-info` | Session or key | No | None |
| `GET steam/open-id-url` | Anonymous | No | None |
| `POST steam/authenticate-via-open-id` | Anonymous | Yes | None |
| `POST steam/register-via-open-id` | Anonymous | Yes | None |
| `GET steam/open-id-link-url` | Bearer only | No | None |
| `POST steam/add-link`, `DELETE steam/remove-link` | Bearer only | No | None |
| `GET {discord,git-hub,gog}/o-auth-url` | Bearer only | No | None |
| `POST`, `DELETE {discord,git-hub,gog}` | Bearer only | No | None |
| `GET {steam,discord,git-hub,gog}/user-info` | Session or key | No | None |
| `PATCH discord/metadata` | Session or key | No | None |
| `POST authentication/logout`, `logout-everywhere` | Bearer only | No | None |
| `GET app-user/profile` | Session or key | No | None |
| `POST app-user/update-profile` | Bearer only | No | None |
| `POST app-user/resend-email-confirmation` | Session or key | Yes | None |
| `POST app-user/confirm-email` | Anonymous | Yes | None |
| `user/integrations` endpoints | Session or key (detach and merge bearer only) | No | None |
| `role-manager` endpoints | Bearer only, `administrator` | No | Required |

## AppUser commands and queries

Every command and query in [Application/AppUser](../src/BUTR.Site.NexusMods.Application/AppUser) is listed below.

### Session, profile, and email

| Type | Purpose |
|---|---|
| `LogoutCommand` | Revoke the current session token |
| `LogoutEverywhereCommand` | Revoke every token for the account |
| `UpdateUserProfileCommand` | Change username or email |
| `ConfirmEmailCommand` | Confirm an email address with the link token |
| `ResendEmailConfirmationCommand` | Issue a new confirmation token and resend |
| `DeliverPendingEmailConfirmationsCommand` | Job: send due confirmation emails |
| `SendTestEmailCommand` | Administrator tool: send a test email |

### Identities and merge

| Type | Purpose |
|---|---|
| `DetachIntegrationCommand` | Move one identity to a new account |
| `MergeAccountCommand` | Redeem a merge ticket |
| `GetUserIntegrationsQuery` | List linked identities with name, profile URL, and `InvalidatedAt` |
| `GetIntegrationDetachPreviewQuery` | Preview listings that a detach would split off |
| `GetIntegrationRemovePreviewQuery` | Preview listings and role grants that a disconnect would remove |

### Roles

| Type | Purpose |
|---|---|
| `SetUserRoleCommand` | Grant `moderator` or `administrator` to one identity in the current tenant |
| `RemoveUserRoleCommand` | Revoke one role or all roles from one identity in the current tenant |
| `GetRoleGrantsQuery` | List all grants in the current tenant |
| `GetUserDirectoryQuery` | Search accounts for the role manager |

### Mod and module links

These belong to mod ownership and are documented in [mods-and-providers.md](mods-and-providers.md).

| Type | Purpose |
|---|---|
| `AddNexusModsModToUserCommand`, `RemoveNexusModsModFromUserCommand` | Staff link or unlink a Nexus Mods mod for a user |
| `AddSteamWorkshopToUserCommand`, `RemoveSteamWorkshopFromUserCommand` | Staff link or unlink a Steam Workshop item for a user |
| `AddModuleToUserCommand`, `RemoveModuleFromUserCommand` | Staff link or unlink a module for a user |
| `GetLinkedModsPaginatedQuery`, `GetLinkedModulesPaginatedQuery` | Manual links, paginated |
| `GetOverviewLinkedModsPaginatedQuery`, `GetAvailableModsPaginatedQuery` | Caller's mods, paginated |

## Security behavior

### Rate limiting

[RateLimitPolicies](../src/BUTR.Site.NexusMods.Server/RateLimiting/RateLimitPolicies.cs) defines a single policy, `authentication`: a fixed window of 30 requests per minute, partitioned by user ID for authenticated callers and by client IP for anonymous callers. Exceeding the limit returns `429`. Behind an untrusted proxy, all anonymous callers share the proxy's IP address; see [configuration.md](configuration.md) for `ForwardedHeaders` configuration.

### Lifetimes

| Item | Lifetime | Where |
|---|---|---|
| Session token | 1 day, no sliding renewal | `AppTokenDefaults` |
| Token state cache | 10 minutes | `UserTokenStateCache` |
| Revoked token row | Sign-out time plus 1 day | `LogoutCommandHandler` |
| Nexus Mods OAuth state and PKCE verifier | 10 minutes, single use | `NexusModsOAuthState` |
| Steam link nonce | 10 minutes, single use | `SteamLinkNonceStore` |
| Steam registration ticket | 15 minutes, single use | `SteamRegistrationTicketStore` |
| Account merge ticket | 5 minutes, single use | `AccountMergeTicketStore` |
| Email confirmation link | 1 day | `AppUserEntity` |
| API key lookup cache | 60 seconds | `ApiKeyAuthenticator` |

OAuth state, link nonces, and registration/merge tickets live in `IMemoryCache`. A server restart clears them and requires users to restart the flow, and multi-instance deployments require a distributed cache for these entries.

### Secrets and settings

The server reads the following configuration sections (secret values are omitted here):

| Section | Settings |
|---|---|
| `NexusModsUsers` | `ClientId`, `RedirectUri` |
| `SteamAPI` | `APIKey`, `Realm`, `RedirectUri` |
| `Discord` | `ClientId`, `ClientSecret`, `RedirectUri`, `BotToken` |
| `GitHub` | `ClientId`, `ClientSecret`, `RedirectUri`, `WebhookSecret` |

Each section has a FluentValidation validator checked at startup in `Program.cs`, though `BotToken` and `WebhookSecret` have no validation rules. The GOG client ID and secret are constants in `GOGAuthClient` rather than configuration settings.

### Other checks

- Outside development, `AppAuthHandler` hides token failure causes and returns `"Token invalid or expired."` instead of exception details.
- Account merge tickets, registration tickets, and link nonces are generated with 256 bits from `RandomNumberGenerator`.
- `ConfirmEmail` compares confirmation tokens using an ordinal string comparison.
- Request validators enforce payload shapes, including `IsValidSteamOpenId()` for Steam queries, email format checks on registration and profile updates, and non-empty codes and tickets.

## Frontend session handling

[token.ts](../src/frontend/src/lib/auth/token.ts) stores the session token as `{ type, value }` under the `token` key in `localStorage`. [http.ts](../src/frontend/src/api/http.ts) attaches it as `Authorization: Bearer` on every request alongside the `Tenant` header.

When a response includes `Authentication-Refresh`, `apiFetch` saves the new token only if the currently stored token still matches the one sent with the request. [AuthContext](../src/frontend/src/lib/auth/AuthContext.tsx) then reloads the profile to reflect the updated roles or integrations. Any `401` response clears the token and ends the session.

On startup, `AuthContext` fetches `app-user/profile` with the stored token. A `401` treats the user as anonymous, while other errors preserve the token and retry with backoff. `logout()` calls `authentication/logout` with `keepalive` before clearing local state so that a copied token cannot remain valid until expiry.

[returnUrl.ts](../src/frontend/src/lib/auth/returnUrl.ts) restricts post-sign-in return addresses to same-origin paths. See [frontend.md](frontend.md) for the rest of the client, including demo mode.

Related documents: [architecture.md](architecture.md), [domain.md](domain.md), [server-api.md](server-api.md), [eventing-and-jobs.md](eventing-and-jobs.md), [crash-reports.md](crash-reports.md) (for GitHub pull-request auto-resolve), [mods-and-providers.md](mods-and-providers.md), [persistence.md](persistence.md), and [development.md](development.md).
