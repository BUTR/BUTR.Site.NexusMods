using BUTR.Site.NexusMods.Server.ApiResults.Services;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using System;

namespace BUTR.Site.NexusMods.Server.ApiResults.Extensions;

internal static class IServiceCollectionExtensions
{
    public static IMvcBuilder AddControllersWithAPIResult(this IServiceCollection services, Action<MvcOptions> configure)
    {
        services.AddSingleton<IProblemDetailsWriter, ApiResultProblemDetailsWriter>();
        services.AddProblemDetails();

        var builder = services.AddControllers(configure).HandleInvalidModelStateError();

        services.Decorate<IActionResultTypeMapper, ApiResultActionResultTypeMapper>();

        return builder;
    }
}