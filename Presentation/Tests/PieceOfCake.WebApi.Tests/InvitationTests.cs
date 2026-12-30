using System.Net;
using System.Net.Http.Headers;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class InvitationTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _guest = api.CreateClient();
    private Guid _menuId;

    /// <summary>
    /// The owner has place 1, Maria place 2, and place 3 is free.
    /// </summary>
    public async Task InitializeAsync ()
    {
        foreach (var client in new[] { _owner, _guest })
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", (await api.RegisterAndLogin($"{Guid.NewGuid():N}@example.com")).AccessToken);

        var mealTypes = await _owner.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types");
        var created = await _owner.PostAsJsonAsync("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-02", numberOfPeople = 3, mealOfTheDayTypes = new[] { mealTypes![0].Id },
            people = new object[] { new { userId = await ApiFixture.GetUserId(_owner) }, new { name = "Maria" } }
        });
        _menuId = (await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MenuGetDto>())!.Id;
    }

    public Task DisposeAsync () => Task.CompletedTask;

    private Task<HttpResponseMessage> Invite (HttpClient client, int place) =>
        client.PostAsync($"/api/menus/{_menuId}/invitations/{place}", null);

    private async Task<string> NewCode (int place) =>
        (await (await Invite(_owner, place)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MenuInvitationCreatedDto>())!.Code;

    [Fact]
    public async Task Invited_User_Should_Join_The_Menu_Once ()
    {
        var code = await NewCode(2);
        var url = $"/api/invitations/{code}";

        // Without signing in, nobody learns anything about the menu.
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().PostAsync($"{url}/accept", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _guest.GetAsync($"/api/menus/{_menuId}")).StatusCode);
        var seen = (await _guest.GetFromJsonAsync<InvitationGetDto>(url))!;
        Assert.Equal((_menuId, "Maria", false), (seen.Menu.Id, seen.PersonName, seen.IsInMenu));

        Assert.Equal(HttpStatusCode.BadRequest, (await _owner.PostAsync($"{url}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _guest.PostAsync($"{url}/accept", null)).StatusCode);
        var menu = (await _guest.GetFromJsonAsync<MenuGetDto>($"/api/menus/{_menuId}"))!;
        Assert.Equal(await ApiFixture.GetUserId(_guest), menu.People.Single(x => x.Place == 2).UserId);

        Assert.Equal(HttpStatusCode.NotFound, (await _guest.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _guest.PostAsync($"{url}/accept", null)).StatusCode);
    }

    [Fact]
    public async Task Only_The_Owner_Should_Invite_And_Cancel ()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Invite(_guest, 3)).StatusCode);
        foreach (var place in new[] { 0, 1, 4 })
            Assert.Equal(HttpStatusCode.BadRequest, (await Invite(_owner, place)).StatusCode);

        string forMaria = await NewCode(2), forFreePlace = await NewCode(3);
        (await _guest.PostAsync($"/api/invitations/{forMaria}/accept", null)).EnsureSuccessStatusCode();

        // The guest can see the menu now, but not change it.
        Assert.Equal(HttpStatusCode.Forbidden, (await Invite(_guest, 3)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _guest.DeleteAsync($"/api/menus/{_menuId}/invitations/3")).StatusCode);
        Assert.Empty((await _guest.GetFromJsonAsync<MenuGetDto>($"/api/menus/{_menuId}"))!.Invitations);
        Assert.Equal(3, Assert.Single((await _owner.GetFromJsonAsync<MenuGetDto>($"/api/menus/{_menuId}"))!.Invitations).Place);

        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync($"/api/menus/{_menuId}/invitations/3")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _guest.GetAsync($"/api/invitations/{forFreePlace}")).StatusCode);
    }
}
