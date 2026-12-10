using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Server.Options;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.Extensions.Options;

using Npgsql;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Services;

[SingletonService<INpgsqlDataSourceProvider>]
internal sealed class NpgsqlDataSourceProvider : INpgsqlDataSourceProvider
{
    private ConnectionStringsOptions _options;

    private NpgsqlDataSource _main;
    private NpgsqlDataSource _replica;

    public NpgsqlDataSourceProvider(IOptionsMonitor<ConnectionStringsOptions> option)
    {
        _options = option.CurrentValue;

        option.OnChange(Listener1);

        _main = null!;
        _replica = null!;
        Rebuild();
    }

    private void Listener1(ConnectionStringsOptions option) => _options = option;

    private void Rebuild()
    {
        _main = new NpgsqlDataSourceBuilder(_options.Main)
            .UseNodaTime()
            .Build();

        _replica = new NpgsqlDataSourceBuilder(_options.Replica)
            .UseNodaTime()
            .Build();
    }

    public NpgsqlDataSource WriteDataSource() => _main;
    public NpgsqlDataSource ReadDataSource() => _replica;
}