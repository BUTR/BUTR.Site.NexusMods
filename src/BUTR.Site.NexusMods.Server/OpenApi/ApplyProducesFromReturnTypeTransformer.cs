using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.ApiResults.Utils;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class ApplyProducesFromReturnTypeTransformer : IOpenApiOperationTransformer
{
    private readonly IActionResultTypeMapper _typeMapper;
    private readonly IOptions<JsonOptions> _jsonOptions;
    private readonly IOptionsSnapshot<OpenApiOptions> _options;

    public ApplyProducesFromReturnTypeTransformer(IActionResultTypeMapper typeMapper, IOptions<JsonOptions> jsonOptions, IOptionsSnapshot<OpenApiOptions> options)
    {
        _typeMapper = typeMapper;
        _jsonOptions = jsonOptions;
        _options = options;
    }

    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        await AddApiResultSchemaAsync(ctx, ct);

        var returnType = ctx.Description.ActionDescriptor switch
        {
            ControllerActionDescriptor ad => ad.MethodInfo.ReturnType,
            _ => null,
        };

        if (returnType is null) return;

        if (ApiResultUtils.IsTaskType(returnType)) returnType = returnType.GetGenericArguments()[0];

        var statusCodes = returnType.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Select(x => x.StatusCode).ToList();

        if (statusCodes.Count == 0) return;

        operation.Responses ??= new();
        operation.Responses.Clear();

        foreach (var statusCode in statusCodes)
        {
            var code = statusCode.ToString();
            if (operation.Responses.ContainsKey(code)) continue;

            var type = statusCode switch
            {
                204 => _typeMapper.GetResultDataType(typeof(object)),
                > 199 and < 300 => _typeMapper.GetResultDataType(returnType),
                _ => _typeMapper.GetResultDataType(typeof(ApiResult)),
            };

            var schema = statusCode switch
            {
                204 => new OpenApiSchema
                {
                    OneOf = new List<IOpenApiSchema>
                    {
                        await ctx.GetOrCreateSchemaAsync(type, cancellationToken: ct),
                        await ctx.GetOrCreateSchemaAsync(typeof(ApiResult), cancellationToken: ct),
                    },
                },
                _ => await ctx.GetOrCreateSchemaAsync(type, cancellationToken: ct),
            };

            var options = _options.Get(ctx.DocumentName);
            var id = options.CreateSchemaReferenceId(JsonTypeInfo.CreateJsonTypeInfo(type, _jsonOptions.Value.JsonSerializerOptions));
            if (id is not null)
            {
                schema.Id ??= id;
            }

            var contentType = typeof(IStreamingSchema).IsAssignableFrom(type)
                ? "application/x-ndjson"
                : "application/json";

            operation.Responses[code] = new OpenApiResponse
            {
                Description = ReasonPhrases.GetReasonPhrase(statusCode),
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    [contentType] = new()
                    {
                        Schema = schema.Id is null ? schema : new OpenApiSchemaReference(schema.Id),
                    },
                }
            };
        }
    }

    private async Task AddApiResultSchemaAsync(OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        if (ctx.Document is null) return;

        var apiResultType = _typeMapper.GetResultDataType(typeof(ApiResult));

        var apiResultSchema = await ctx.GetOrCreateSchemaAsync(apiResultType, cancellationToken: ct);
        if (apiResultSchema is null) return;

        var options = _options.Get(ctx.DocumentName);

        var id = options.CreateSchemaReferenceId(JsonTypeInfo.CreateJsonTypeInfo(apiResultType, _jsonOptions.Value.JsonSerializerOptions));
        if (id is null) return;

        ctx.Document.Components ??= new();
        ctx.Document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        ctx.Document.Components.Schemas[id] = apiResultSchema;
    }
}