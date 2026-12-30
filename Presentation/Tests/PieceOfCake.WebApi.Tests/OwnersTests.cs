using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class OwnersTests(ApiFixture api) : IAsyncLifetime
{
    private readonly string _ownerEmail = $"{Guid.NewGuid():N}@example.com";
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _someoneElse = api.CreateSignedInClient(ApiFixture.NoClaims);
    private readonly HttpClient _editor = api.CreateSignedInClient(Claims.CanEdit);
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);
    private Guid _ownerId;

    public async Task InitializeAsync ()
    {
        var token = await api.RegisterAndLogin(_ownerEmail);
        _owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        _ownerId = await ApiFixture.GetUserId(_owner);
    }

    public Task DisposeAsync () => Task.CompletedTask;

    private static async Task<T> Read<T> (HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<object> NewDish () => new
    {
        name = "Soup", description = "Description", servingSize = 2,
        mealOfTheDayTypeIds = new[] { (await _owner.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types"))![0].Id },
        ingredientsDtos = new[]
        {
            new
            {
                quantity = 1,
                measureUnitId = (await _owner.GetFromJsonAsync<MeasureUnitGetDto[]>("/api/measure-units"))![0].Id,
                productId = (await _owner.GetFromJsonAsync<ProductGetDto[]>("/api/products"))![0].Id
            }
        }
    };

    /// <summary>
    /// For creating and for editing a menu. Each ignores the fields of the other.
    /// </summary>
    private async Task<object> NewMenu (params object?[] people) => new
    {
        startDate = "2026-01-01", endDate = "2026-01-02", people, numberOfPeople = people.Length,
        mealOfTheDayTypes = new[]
        {
            (await _owner.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types"))!.First(x => x.Name == "Lunch").Id
        }
    };

    private static object User (Guid userId) => new { userId };

    private static object WithId (object body, Guid id)
    {
        var json = System.Text.Json.JsonSerializer.SerializeToNode(body)!;
        json["id"] = id;
        return json;
    }

    [Fact]
    public async Task Dish_Should_Only_Be_Changed_By_Its_Owner_Or_With_The_Claim ()
    {
        var body = await NewDish();
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", body), HttpStatusCode.Created);
        var url = $"/api/dishes/{dish.Id}";
        var update = WithId(body, dish.Id);

        Assert.True((await _owner.GetFromJsonAsync<DishDto>(url))!.CanChange);
        Assert.False((await _someoneElse.GetFromJsonAsync<DishDto>(url))!.CanChange);
        Assert.True((await _editor.GetFromJsonAsync<DishDto>(url))!.CanChange);
        Assert.True((await _admin.GetFromJsonAsync<DishDto>(url))!.CanChange);

        foreach (var refused in new[] { await _someoneElse.PutAsJsonAsync(url, update), await _someoneElse.DeleteAsync(url) })
            Assert.Contains("by its owner", (await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden)).Detail);

        await Read<DishDto>(await _owner.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        await Read<DishDto>(await _editor.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        await Read<DishDto>(await _admin.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        // The owner stays the same when someone else changes the dish.
        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync(url)).StatusCode);

        dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", body), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.NoContent, (await _editor.DeleteAsync($"/api/dishes/{dish.Id}")).StatusCode);
    }

    [Fact]
    public async Task Starting_Dish_Should_Only_Be_Changed_With_The_Claim ()
    {
        var id = (await _owner.GetFromJsonAsync<DishDto[]>("/api/dishes"))!.First(x => x.Name == "Lentil soup").Id;

        await Read<ProblemDetails>(await _owner.DeleteAsync($"/api/dishes/{id}"), HttpStatusCode.Forbidden);
        Assert.True((await _editor.GetFromJsonAsync<DishDto>($"/api/dishes/{id}"))!.CanChange);
        Assert.True((await _admin.GetFromJsonAsync<DishDto>($"/api/dishes/{id}"))!.CanChange);
    }

    [Theory]
    [InlineData(ApiFixture.NoClaims)]
    [InlineData(Claims.CanEdit)]
    [InlineData(Claims.CanReview)]
    public async Task Menu_Should_Look_Missing_To_Others (string access)
    {
        var someoneElse = api.CreateSignedInClient(access);
        var body = await NewMenu(User(_ownerId));
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}";
        var update = WithId(body, menu.Id);

        foreach (var refused in new[]
        {
            await someoneElse.GetAsync(url), await someoneElse.PutAsJsonAsync(url, update),
            await someoneElse.PostAsync($"{url}/calendar", null), await someoneElse.DeleteAsync(url)
        })
            await Read<ProblemDetails>(refused, HttpStatusCode.NotFound);
        Assert.DoesNotContain(menu.Id, (await someoneElse.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!.Select(x => x.Id));

        Assert.Equal([menu.Id], (await _owner.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!.Select(x => x.Id));
        await Read<MenuGetDto>(await _owner.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        await Read<MenuGetDto>(await _owner.PostAsync($"{url}/calendar", null), HttpStatusCode.OK);

        // An administrator can open it, but doesn't find it between their own menus.
        Assert.DoesNotContain(menu.Id, (await _admin.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!.Select(x => x.Id));
        await Read<MenuGetDto>(await _admin.GetAsync(url), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Linked_User_Should_See_The_Menu_And_Be_Able_To_Leave ()
    {
        var linkedId = await ApiFixture.GetUserId(_someoneElse);
        MenuPersonGetDto owner = new(1, _ownerId, _ownerEmail, null), maria = new(2, null, null, "Maria");
        MenuPersonGetDto linked = new(3, linkedId, "test-@example.com", null);
        var body = await NewMenu(User(_ownerId), new { name = "Maria" }, User(linkedId));
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}";
        Assert.Equal(3, menu.NumberOfPeople);
        Assert.Equal([owner, maria, linked], menu.People);

        var seen = await Read<MenuGetDto>(await _someoneElse.GetAsync(url), HttpStatusCode.OK);
        Assert.Equal([owner, maria, linked], seen.People);
        Assert.Equal((_ownerEmail, false), (seen.OwnerEmail, seen.CanChange));

        foreach (var refused in new[]
        {
            await _someoneElse.PutAsJsonAsync(url, WithId(body, menu.Id)), await _someoneElse.DeleteAsync(url),
            await _someoneElse.PostAsync($"{url}/calendar", null), await _someoneElse.DeleteAsync($"{url}/people/2"),
            await _someoneElse.PostAsJsonAsync($"{url}/people", new { name = "Ivan" })
        })
            await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden);

        Assert.Equal(HttpStatusCode.NoContent, (await _someoneElse.DeleteAsync($"{url}/people/3")).StatusCode);
        await Read<ProblemDetails>(await _someoneElse.GetAsync(url), HttpStatusCode.NotFound);

        var added = await _owner.PostAsJsonAsync($"{url}/people", new { email = linked.Email });
        Assert.Equal([owner, maria, linked], (await Read<MenuGetDto>(added, HttpStatusCode.OK)).People);

        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync($"{url}/people/2")).StatusCode);
        added = await _owner.PostAsJsonAsync($"{url}/people", new { name = "Ivan" });
        Assert.Equal([owner, maria with { Name = "Ivan" }, linked], (await Read<MenuGetDto>(added, HttpStatusCode.OK)).People);
    }

    [Fact]
    public async Task Users_Should_See_What_They_Eat_On_A_Date ()
    {
        var body = await NewMenu(new { name = "Maria" }, User(await ApiFixture.GetUserId(_someoneElse)), User(_ownerId));
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);
        Assert.Null(menu.Name);
        Assert.Empty((await _owner.GetFromJsonAsync<MenuMealsGetDto[]>("/api/meals?date=2026-01-01"))!);

        await Read<MenuGetDto>(await _owner.PostAsync($"/api/menus/{menu.Id}/calendar", null), HttpStatusCode.OK);
        var update = (System.Text.Json.Nodes.JsonNode)WithId(body, menu.Id);
        update["name"] = "Holiday";
        menu = await Read<MenuGetDto>(await _owner.PutAsJsonAsync($"/api/menus/{menu.Id}", update), HttpStatusCode.OK);

        Assert.Equal("Holiday", menu.Name);
        Assert.Equal(2, menu.CalendarItems.Count());
        var title = new MenuTitleDto { Id = menu.Id, OwnerEmail = _ownerEmail, StartDate = menu.StartDate, EndDate = menu.EndDate, Name = "Holiday" };
        foreach (var day in menu.CalendarItems)
            foreach (var (client, place) in new[] { (_someoneElse, 2), (_owner, 3) })
            {
                var menus = await client.GetFromJsonAsync<MenuMealsGetDto[]>($"/api/meals?date={day.Date:yyyy-MM-dd}");
                // Other tests can add this user to their menus too.
                var meal = Assert.Single(Assert.Single(menus!, x => x.Menu == title).Meals);
                var planned = Assert.Single(day.MealOfTheDayTypeDtos);
                Assert.Equal(("Lunch", planned.Dishes.ElementAt(place - 1)), (meal.MealOfTheDayType.Name, meal.Dish));
            }

        // An administrator can see the menu, but doesn't eat from it.
        foreach (var (client, date) in new[] { (_admin, "2026-01-01"), (_owner, "2025-12-31"), (_owner, "2026-01-03") })
            Assert.DoesNotContain((await client.GetFromJsonAsync<MenuMealsGetDto[]>($"/api/meals?date={date}"))!, x => x.Menu.Id == menu.Id);

        foreach (var query in new[] { "", "?date=", "?date=today" })
            await Read<ProblemDetails>(await _owner.GetAsync($"/api/meals{query}"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Menu_Should_Only_Be_For_Registered_Users_And_Names ()
    {
        var unknownId = Guid.NewGuid();
        const string either = "either a user or a name";

        foreach (var (people, error) in new (object?[], string)[]
        {
            ([User(_ownerId), User(unknownId)], $"no registered users with these ids: {unknownId}."), ([new { userId = "anna" }], "people[0].userId"),
            ([User(_ownerId), User(_ownerId)], "only be in a menu once"), ([new { name = "Maria" }, new { name = "maria" }], "only be in a menu once"),
            ([], "one or more people"), ([new { }], either), ([null], either), ([new { userId = _ownerId, name = "Anna" }], either)
        })
        {
            var refused = await _owner.PostAsJsonAsync("/api/menus", await NewMenu(people));
            var answer = await refused.Content.ReadAsStringAsync();
            Assert.True(refused.StatusCode == HttpStatusCode.BadRequest && answer.Contains(error), $"{error}: {refused.StatusCode} {answer}");
        }

        Assert.Empty((await _owner.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!);
    }

    [Fact]
    public async Task Person_Should_Need_A_Free_Place_And_An_Account_Or_Name ()
    {
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", await NewMenu(User(_ownerId))), HttpStatusCode.Created);

        foreach (var (person, error) in new (object, string)[]
        {
            (new { email = "test-@example.com" }, "no free place"), (new { name = "Maria" }, "no free place"),
            (new { email = "unknown@example.com" }, "no account with the email address"), (new { }, "either a user or a name")
        })
        {
            var refused = await _owner.PostAsJsonAsync($"/api/menus/{menu.Id}/people", person);
            Assert.Contains(error, (await Read<ProblemDetails>(refused, HttpStatusCode.BadRequest)).Detail);
        }
    }
}
