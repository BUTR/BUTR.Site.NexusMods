using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Shared.Queries;

internal abstract class IntegrationUserInfoQueryHandlerBase<TQuery, TModel, TConfig>(
    ICurrentUserService userService,
    IIntegrationService integrationService,
    IIntegrationHealthService integrationHealthService) : IAppQueryHandler<TQuery, TModel?>
    where TQuery : class, IAppQuery<TModel>
    where TModel : class
    where TConfig : class
{
    protected abstract string ProviderName { get; }
    protected abstract string? GetLinkedUserId(ICurrentUserService userService);
    protected abstract JsonTypeInfo<TConfig> ConfigTypeInfo { get; }
    protected abstract Task<TModel?> FetchUserInfoAsync(TConfig configuration, CancellationToken ct);

    public async ValueTask<Result<TModel?>> Handle(TQuery query, CancellationToken ct)
    {
        var linkedUserId = GetLinkedUserId(userService);
        if (linkedUserId is null)
            return new AccessDeniedException($"User does not have a linked {ProviderName} account!");

        var (integration, configuration) = await integrationService.GetDataOrThrowAsync(IntegrationUserId.From(linkedUserId), ConfigTypeInfo, ct);

        var result = await FetchUserInfoAsync(configuration, ct);
        if (result is null)
            await integrationHealthService.ValidateAndRecordAsync(integration, ct);
        return result;
    }
}