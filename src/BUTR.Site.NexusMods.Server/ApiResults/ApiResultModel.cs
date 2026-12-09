using Microsoft.AspNetCore.Mvc;

namespace BUTR.Site.NexusMods.Server.ApiResults;

internal record ApiResultModel<TValue>(TValue? Value, ProblemDetails? Error)
{
    public static ApiResultModel<TValue> From(ApiResult<TValue> apiResult) => new(apiResult.Value, apiResult.Error);
}

internal record ApiResultModel(ProblemDetails? Error)
{
    public static ApiResultModel From(ApiResult apiResult) => new(apiResult.Error);
    public static ApiResultModel From(ApiResultNoContent apiResult) => new(apiResult.Error);
}