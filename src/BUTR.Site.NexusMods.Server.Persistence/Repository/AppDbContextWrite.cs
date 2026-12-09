using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Server.Persistence.Repository;

public sealed class AppDbContextWrite : BaseAppDbContext
{
    public AppDbContextWrite(
        INpgsqlDataSourceProvider dataSourceProvider,
        IEntityConfigurationFactory entityConfigurationFactory,
        DbContextOptions<AppDbContextWrite> options) : base(dataSourceProvider, entityConfigurationFactory, options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.TrackAll);

        base.OnConfiguring(optionsBuilder);
    }
}