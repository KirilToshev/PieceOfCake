using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class RolesTests(ApiFixture api)
{
    private const string AdminsUrl = "/api/roles/admin/users";

    private readonly HttpClient _admin = api.CreateSignedInClient(ApiFixture.FirstAdmin);

    private static async Task<string> ReadError (HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail!;
    }

    [Fact]
    public async Task Role_Should_Be_Given_And_Taken_Away ()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var client = api.CreateClient();
        var token = await api.RegisterAndLogin(email);

        // Twice, because giving a role again is fine.
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsJsonAsync(AdminsUrl, new { email })).StatusCode);
        var user = Assert.Single((await _admin.GetFromJsonAsync<UserGetDto[]>(AdminsUrl))!, x => x.Email == email);
        Assert.Equal([Roles.Admin], await ReadRolesAfterRefresh());

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"{AdminsUrl}/{user.Id}")).StatusCode);
        Assert.DoesNotContain(user, (await _admin.GetFromJsonAsync<UserGetDto[]>(AdminsUrl))!);
        Assert.Empty(await ReadRolesAfterRefresh());

        async Task<IEnumerable<string>> ReadRolesAfterRefresh ()
        {
            var response = await client.PostAsJsonAsync("/api/account/refresh", new { token.RefreshToken });
            token = (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
            return (await client.GetFromJsonAsync<AccountGetDto>("/api/account"))!.Roles;
        }
    }

    [Fact]
    public async Task Claim_To_Manage_Administrators_Should_Go_With_The_Role ()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await api.RegisterAndLogin(email, ApiFixture.FirstAdmin)).AccessToken);
        var id = await ApiFixture.GetUserId(client);
        Assert.Contains(id, await ReadManagers());

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"{AdminsUrl}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsJsonAsync(AdminsUrl, new { email })).StatusCode);
        Assert.DoesNotContain(id, await ReadManagers());

        async Task<IEnumerable<Guid>> ReadManagers () =>
            (await _admin.GetFromJsonAsync<UserGetDto[]>($"/api/claims/{Claims.CanManageAdmin}/users"))!.Select(x => x.Id);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("Admin")]
    public async Task Administrators_Should_Keep_Their_Own_Role (string role)
    {
        var url = $"/api/roles/{role}/users";
        var email = (await _admin.GetFromJsonAsync<AccountGetDto>("/api/account"))!.Email;
        var self = Assert.Single((await _admin.GetFromJsonAsync<UserGetDto[]>(url))!, x => x.Email == email);

        Assert.Contains("your own admin role", await ReadError(await _admin.DeleteAsync($"{url}/{self.Id}"), HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Missing_User_Or_Role_Should_Return_Not_Found ()
    {
        var id = Guid.NewGuid();

        Assert.Contains("nobody@example.com", await ReadError(
            await _admin.PostAsJsonAsync(AdminsUrl, new { email = "nobody@example.com" }), HttpStatusCode.NotFound));
        Assert.Contains(id.ToString(), await ReadError(await _admin.DeleteAsync($"{AdminsUrl}/{id}"), HttpStatusCode.NotFound));
        Assert.Contains("cook", await ReadError(await _admin.GetAsync("/api/roles/cook/users"), HttpStatusCode.NotFound));
    }
}
