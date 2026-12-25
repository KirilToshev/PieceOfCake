using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.DAL;
using Testcontainers.MsSql;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Runs the Web API against SQL Server in Docker, with the starting data.
/// All tests share the database, so each one creates its own items with unique names.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Keep the same image as docker-compose.yml.
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    protected override void ConfigureWebHost (IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:SqlDatabase", _container.GetConnectionString().Replace("Database=master", "Database=PieceOfCake"));

    public async Task InitializeAsync ()
    {
        await _container.StartAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PocDbContext>().Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync ()
    {
        await base.DisposeAsync();
        await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Web API";
}
