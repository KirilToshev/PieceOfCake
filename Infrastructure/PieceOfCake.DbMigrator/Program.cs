using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL;

// Applies the pending migrations, adds the starting data and exits. A failure gives a non-zero exit code.
// The EF Core tools also start this project, but only run it as far as builder.Build().
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // Finds appsettings.json whichever folder the migrator is started from.
    ContentRootPath = AppContext.BaseDirectory
});

var connectionString = builder.Configuration.GetConnectionString("SqlDatabase")
    ?? throw new InvalidOperationException("Connection string 'SqlDatabase' not found.");

builder.Services.AddLocalization();
builder.Services.AddSingleton<IResources, Resources>();
builder.Services.AddDataAccess(connectionString);

using var host = builder.Build();
await using var scope = host.Services.CreateAsyncScope();

await scope.ServiceProvider.GetRequiredService<PocDbContext>().Database.MigrateAsync();

host.Services.GetRequiredService<ILogger<Program>>().LogInformation("The database is up to date.");
