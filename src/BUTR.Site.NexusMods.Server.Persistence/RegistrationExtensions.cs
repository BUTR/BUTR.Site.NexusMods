using BUTR.Site.NexusMods.Server.Persistence.Interceptors;
using BUTR.Site.NexusMods.Server.Persistence.Repository;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Server.Persistence;

public static class RegistrationExtensions
{
    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.ConfigureServices_BUTR_Site_NexusMods_Server_Persistence();

        services.AddEntityConfigurations();

        services.AddSingleton<SlowCommandInterceptor>();

        services.AddDbContext<BaseAppDbContext>((sp, opt) => opt.AddInterceptors(sp.GetRequiredService<SlowCommandInterceptor>()), ServiceLifetime.Scoped);
        services.AddDbContextFactory<AppDbContextRead>((sp, opt) => opt.AddInterceptors(sp.GetRequiredService<SlowCommandInterceptor>()), ServiceLifetime.Scoped);
        services.AddDbContextFactory<AppDbContextWrite>((sp, opt) => opt.AddInterceptors(sp.GetRequiredService<SlowCommandInterceptor>()), ServiceLifetime.Scoped);

        return services;
    }
}