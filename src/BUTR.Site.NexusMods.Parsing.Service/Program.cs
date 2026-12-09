using BUTR.Site.NexusMods.Parsing.Service;

using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting parsing service");

    var app = ParsingServiceApp.CreateBuilder(args).Build();
    ParsingServiceApp.Configure(app);
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Parsing service terminated unexpectedly");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
