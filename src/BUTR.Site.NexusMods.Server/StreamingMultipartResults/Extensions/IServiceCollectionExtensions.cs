using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Server.StreamingMultipartResults.Extensions;

internal static class IServiceCollectionExtensions
{
    public static IServiceCollection AddStreamingMultipartResult(this IServiceCollection services)
    {
        return services.AddSingleton<IActionResultExecutor<StreamingMultipartResult>>(new StreamingMultipartResultExecutor());
    }
}