using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class ClaimsTests(ApiFixture api)
{
    private const string EditorsUrl = "/api/claims/canEdit/users";

    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    private static async Task<string> ReadError (HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail!;
    }

    [Theory]
    [InlineData(EditorsUrl)]
    // The claim has to work, however someone writes its name in the address.
    [InlineData("/api/claims/CANEDIT/users")]
    public async Task Claim_Should_Be_Given_And_Taken_Away (string url)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var client = api.CreateClient();
        var token = await api.RegisterAndLogin(email);
        Assert.Equal(HttpStatusCode.Forbidden, await AddMeasureUnitAfterRefresh());

        // Twice, because giving a claim again is fine.
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsJsonAsync(url, new { email })).StatusCode);
        var user = Assert.Single((await _admin.GetFromJsonAsync<UserGetDto[]>(EditorsUrl))!, x => x.Email == email);
        Assert.DoesNotContain(user, (await _admin.GetFromJsonAsync<UserGetDto[]>("/api/claims/canReview/users"))!);
        Assert.Equal(HttpStatusCode.Created, await AddMeasureUnitAfterRefresh());

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"{url}/{user.Id}")).StatusCode);
        Assert.DoesNotContain(user, (await _admin.GetFromJsonAsync<UserGetDto[]>(EditorsUrl))!);
        Assert.Equal(HttpStatusCode.Forbidden, await AddMeasureUnitAfterRefresh());

        async Task<HttpStatusCode> AddMeasureUnitAfterRefresh ()
        {
            var response = await client.PostAsJsonAsync("/api/account/refresh", new { token.RefreshToken });
            token = (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
            return (await client.PostAsJsonAsync("/api/measure-units", new { name = $"{Guid.NewGuid():N}" })).StatusCode;
        }
    }

    [Fact]
    public async Task Missing_User_Or_Claim_Should_Return_Not_Found ()
    {
        var id = Guid.NewGuid();
        var someone = new { email = "test-canEdit@example.com" };

        Assert.Contains("nobody@example.com", await ReadError(await _admin.PostAsJsonAsync(EditorsUrl, new { email = "nobody@example.com" })));
        Assert.Contains(id.ToString(), await ReadError(await _admin.DeleteAsync($"{EditorsUrl}/{id}")));

        // Nobody can make up a claim.
        Assert.Contains("canCook", await ReadError(await _admin.GetAsync("/api/claims/canCook/users")));
        Assert.Contains("canCook", await ReadError(await _admin.PostAsJsonAsync("/api/claims/canCook/users", someone)));
        Assert.Contains("canCook", await ReadError(await _admin.DeleteAsync($"/api/claims/canCook/users/{id}")));
    }
}
