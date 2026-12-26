using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.DAL;
using Testcontainers.MsSql;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Runs the Web API against SQL Server in Docker, with the starting data and one user.
/// All tests share the database, so each one creates its own items with unique names.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Keep the same image as docker-compose.yml.
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
    private string? _token;

    /// <summary>
    /// A client for the endpoints that need a login. <see cref="WebApplicationFactory{T}.CreateClient()"/> isn't signed in.
    /// </summary>
    public HttpClient CreateSignedInClient ()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return client;
    }

    protected override void ConfigureWebHost (IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:SqlDatabase", _container.GetConnectionString().Replace("Database=master", "Database=PieceOfCake"));

    public async Task InitializeAsync ()
    {
        await _container.StartAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PocDbContext>().Database.MigrateAsync();

        var client = CreateClient();
        var credentials = new { email = "tests@example.com", password = "Correct-horse-1" };
        (await client.PostAsJsonAsync("/api/account/register", credentials)).EnsureSuccessStatusCode();
        var login = (await client.PostAsJsonAsync("/api/account/login", credentials)).EnsureSuccessStatusCode();
        _token = (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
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
