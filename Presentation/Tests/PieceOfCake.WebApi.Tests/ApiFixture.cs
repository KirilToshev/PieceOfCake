using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.DAL;
using PieceOfCake.DAL.Identity;
using Testcontainers.Mailpit;
using Testcontainers.MsSql;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Runs the Web API against SQL Server and a test mail server in Docker, with the starting data and a user for each role.
/// All tests share the database, so each one creates its own items with unique names.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string MailImage = "axllent/mailpit:v1.35.1";

    // Keep the same images as docker-compose.yml.
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
    private readonly MailpitContainer _mail = new MailpitBuilder(MailImage).Build();
    private readonly Dictionary<string, string> _tokens = [];

    public const string NoClaims = "";

    /// <summary>
    /// What infra/main/first-admin.sql gives: the role, and the claim to take it away from others.
    /// </summary>
    public const string FirstAdmin = "firstAdmin";

    /// <summary>
    /// A client for the endpoints that need a login. <see cref="WebApplicationFactory{T}.CreateClient()"/> isn't signed in.
    /// </summary>
    /// <param name="access"><see cref="Roles.Admin"/>, <see cref="FirstAdmin"/>, one of the <see cref="Claims"/> or <see cref="NoClaims"/>.</param>
    public HttpClient CreateSignedInClient (string access)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _tokens[access]);
        return client;
    }

    public static async Task<Guid> GetUserId (HttpClient client) =>
        (await client.GetFromJsonAsync<AccountGetDto>("/api/account"))!.Id;

    /// <summary>
    /// The fields of a valid dish, for lunch unless another meal type is given.
    /// </summary>
    public async Task<object> NewDish (string name = "Soup", Guid? mealTypeId = null)
    {
        var client = CreateSignedInClient(NoClaims);
        mealTypeId ??= (await client.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types"))!.Single(x => x.Name == "Lunch").Id;
        return new
        {
            name, description = "Description", servingSize = 2, mealOfTheDayTypeIds = new[] { mealTypeId },
            ingredientsDtos = new[]
            {
                new
                {
                    quantity = 1,
                    measureUnitId = (await client.GetFromJsonAsync<MeasureUnitGetDto[]>("/api/measure-units"))![0].Id,
                    productId = (await client.GetFromJsonAsync<ProductGetDto[]>("/api/products"))!.First(x => !x.IsPrivate).Id
                }
            }
        };
    }

    /// <summary>
    /// The lentil soup of the starting data, which is public and has no owner.
    /// </summary>
    public async Task<Guid> FindStartingDish () =>
        (await CreateSignedInClient(NoClaims).GetFromJsonAsync<PageDto<DishDto>>("/api/dishes/page?text=lentil soup"))!.Items.Single(x => x.Name == "Lentil soup").Id;

    public async Task<AccessTokenResponse> RegisterAndLogin (string email, string access = NoClaims)
    {
        var client = CreateClient();
        var credentials = new { email, password = "Correct-horse-1" };
        (await client.PostAsJsonAsync("/api/account/register", credentials)).EnsureSuccessStatusCode();
        await using (var scope = Services.CreateAsyncScope())
        {
            // Without the code from the email. AccountTests uses the real way.
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await userManager.FindByEmailAsync(email))!;
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
            if (access is Roles.Admin or FirstAdmin)
                await userManager.AddToRoleAsync(user, Roles.Admin);
            if (access is not (Roles.Admin or NoClaims))
                await userManager.AddClaimAsync(user, new Claim(access == FirstAdmin ? Claims.CanManageAdmin : access, Claims.Yes));
        }

        var login = (await client.PostAsJsonAsync("/api/account/login", credentials)).EnsureSuccessStatusCode();
        return (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }

    /// <summary>
    /// All emails that arrived for this address, the newest first.
    /// </summary>
    public async Task<IReadOnlyList<Email>> GetEmails (string to)
    {
        using var client = new HttpClient { BaseAddress = new Uri(_mail.GetWebAddress()) };
        var found = await client.GetFromJsonAsync<EmailList>($"api/v1/search?query={Uri.EscapeDataString($"to:\"{to}\"")}");
        return await Task.WhenAll(found!.Messages.Select(async x => (await client.GetFromJsonAsync<Email>($"api/v1/message/{x.Id}"))!));
    }

    public record Email (string Subject, string Text)
    {
        public string Code => Regex.Match(Text, @"\b\d{6}\b").Value;
    }

    private record EmailList (EmailListItem[] Messages);

    private record EmailListItem (string Id);

    protected override void ConfigureWebHost (IWebHostBuilder builder) => builder
        .UseSetting("ConnectionStrings:SqlDatabase", _container.GetConnectionString().Replace("Database=master", "Database=PieceOfCake"))
        .UseSetting("Email:Host", _mail.Hostname)
        .UseSetting("Email:Port", _mail.SmtpPort.ToString())
        .ConfigureTestServices(services => services.AddSingleton<IStartupFilter, NewAddressForEveryRequest>());

    /// <summary>
    /// Requests in a test have no internet address. This gives each one its own, so the tests don't use up the limits of each other.
    /// </summary>
    private class NewAddressForEveryRequest : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure (Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextStep) =>
            {
                context.Connection.RemoteIpAddress ??= new IPAddress(RandomNumberGenerator.GetBytes(4));
                return nextStep();
            });
            next(app);
        };
    }

    public async Task InitializeAsync ()
    {
        await Task.WhenAll(_container.StartAsync(), _mail.StartAsync());
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PocDbContext>().Database.MigrateAsync();

        foreach (var access in new[] { NoClaims, Claims.CanEdit, Claims.CanReview, Claims.CanManageAdmin, Roles.Admin, FirstAdmin })
            _tokens[access] = (await RegisterAndLogin($"test-{access}@example.com", access)).AccessToken;
    }

    async Task IAsyncLifetime.DisposeAsync ()
    {
        await base.DisposeAsync();
        await _container.DisposeAsync();
        await _mail.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Web API";
}
