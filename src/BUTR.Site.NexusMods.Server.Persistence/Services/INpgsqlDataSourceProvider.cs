using Npgsql;

namespace BUTR.Site.NexusMods.Server.Persistence.Services;

public interface INpgsqlDataSourceProvider
{
    NpgsqlDataSource WriteDataSource();
    NpgsqlDataSource ReadDataSource();
}