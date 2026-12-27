using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.DAL;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Accounts;
using Testcontainers.MsSql;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Runs the Web API against SQL Server in Docker, with the starting data and a user for each role.
/// All tests share the database, so each one creates its own items with unique names.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Keep the same image as docker-compose.yml.
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
    private readonly Dictionary<string, string> _tokens = [];

    public const string NoRole = "";

    /// <summary>
    /// A client for the endpoints that need a login. <see cref="WebApplicationFactory{T}.CreateClient()"/> isn't signed in.
    /// </summary>
    public HttpClient CreateSignedInClient (string role)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _tokens[role]);
        return client;
    }

    public static async Task<Guid> GetUserId (HttpClient client) =>
        (await client.GetFromJsonAsync<AccountGetDto>("/api/account"))!.Id;

    public async Task<AccessTokenResponse> RegisterAndLogin (string email, string role = NoRole)
    {
        var client = CreateClient();
        var credentials = new { email, password = "Correct-horse-1" };
        (await client.PostAsJsonAsync("/api/account/register", credentials)).EnsureSuccessStatusCode();
        if (role != NoRole)
        {
            await using var scope = Services.CreateAsyncScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            await userManager.AddToRoleAsync((await userManager.FindByEmailAsync(email))!, role);
        }

        var login = (await client.PostAsJsonAsync("/api/account/login", credentials)).EnsureSuccessStatusCode();
        return (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }

    protected override void ConfigureWebHost (IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:SqlDatabase", _container.GetConnectionString().Replace("Database=master", "Database=PieceOfCake"));

    public async Task InitializeAsync ()
    {
        await _container.StartAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PocDbContext>().Database.MigrateAsync();

        foreach (var role in new[] { NoRole, Roles.Reviewer, Roles.Admin })
            _tokens[role] = (await RegisterAndLogin($"test-{role}@example.com", role)).AccessToken;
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
