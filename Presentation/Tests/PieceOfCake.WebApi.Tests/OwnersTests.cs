using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.DAL;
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

    /// <summary>
    /// For creating and for editing a menu. Editing ignores the people.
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

    private async Task MakePublic (Guid dishId)
    {
        var asked = await Read<DishDto>(await _owner.PostAsync($"/api/dishes/{dishId}/approval-request", null), HttpStatusCode.OK);
        var approved = await _admin.PostAsJsonAsync($"/api/dishes/{dishId}/approve", new DishApproveDto(asked.Review!.RequestedAt));
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);
    }

    /// <summary>
    /// Whether the dish is in the list of this user, and in a search of the public dishes or their private ones.
    /// </summary>
    private static async Task<(bool IsListed, bool IsFound)> Find (HttpClient client, DishDto dish)
    {
        var listed = await client.GetFromJsonAsync<DishDto[]>("/api/dishes");
        var url = $"/api/dishes/page?text={dish.Name[1..].ToUpperInvariant()}&isPrivate=";
        var found = (await client.GetFromJsonAsync<PageDto<DishDto>>(url + "false"))!.Items
            .Concat((await client.GetFromJsonAsync<PageDto<DishDto>>(url + "true"))!.Items);
        return (listed!.Any(x => x.Id == dish.Id), found.Any(x => x.Id == dish.Id));
    }

    [Theory]
    [InlineData(ApiFixture.NoClaims)]
    [InlineData(Claims.CanEdit)]
    [InlineData(Claims.CanReview)]
    public async Task Private_Dish_Should_Look_Missing_To_Others (string access)
    {
        var someoneElse = api.CreateSignedInClient(access);
        var body = await api.NewDish($"Soup {Guid.NewGuid():N}");
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", body), HttpStatusCode.Created);
        var url = $"/api/dishes/{dish.Id}";
        var update = WithId(body, dish.Id);

        foreach (var refused in new[]
        {
            await someoneElse.GetAsync(url), await someoneElse.PutAsJsonAsync(url, update), await someoneElse.DeleteAsync(url)
        })
            Assert.Contains("does not exist", (await Read<ProblemDetails>(refused, HttpStatusCode.NotFound)).Detail);
        Assert.Equal((false, false), await Find(someoneElse, dish));
        var search = $"/api/dishes/page?text={dish.Name}&isPrivate=true&includePrivate=true";
        foreach (var client in new[] { someoneElse, _owner })
            Assert.Contains("Only an administrator", (await Read<ProblemDetails>(await client.GetAsync(search), HttpStatusCode.Forbidden)).Detail);

        Assert.Equal((true, true), await Find(_owner, dish));
        Assert.True((await _owner.GetFromJsonAsync<DishDto>(url))!.CanChange);
        await Read<DishDto>(await _owner.PutAsJsonAsync(url, update), HttpStatusCode.OK);

        // Administrators can open it by its address, but only find it when they ask for private dishes.
        Assert.Equal((false, false), await Find(_admin, dish));
        Assert.Equal([dish.Id], (await _admin.GetFromJsonAsync<PageDto<DishDto>>(search))!.Items.Select(x => x.Id));
        Assert.True((await _admin.GetFromJsonAsync<DishDto>(url))!.CanChange);
        await Read<DishDto>(await _admin.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        // The owner stays the same when someone else changes the dish.
        Assert.Equal((true, true), await Find(_owner, dish));
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Public_Dish_Should_Be_Seen_By_Everyone_But_Only_Changed_By_Its_Owner_Or_With_The_Claim ()
    {
        var body = await api.NewDish($"Soup {Guid.NewGuid():N}");
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", body), HttpStatusCode.Created);
        var url = $"/api/dishes/{dish.Id}";
        var update = WithId(body, dish.Id);
        await MakePublic(dish.Id);

        Assert.Equal((true, true), await Find(_owner, dish));
        foreach (var (client, canChange) in new[] { (_someoneElse, false), (_editor, true), (_admin, true) })
        {
            Assert.Equal((false, true), await Find(client, dish));
            Assert.Equal(canChange, (await client.GetFromJsonAsync<DishDto>(url))!.CanChange);
        }

        foreach (var refused in new[] { await _someoneElse.PutAsJsonAsync(url, update), await _someoneElse.DeleteAsync(url) })
            Assert.Contains("by its owner or an editor", (await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden)).Detail);

        // It stays public when an editor or an administrator changes it.
        await Read<DishDto>(await _editor.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        await Read<DishDto>(await _admin.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        Assert.Equal((false, true), await Find(_someoneElse, dish));
        Assert.Equal(HttpStatusCode.NoContent, (await _editor.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Private_Dish_Should_Only_Be_Read_By_People_Who_Own_A_Menu_With_It_Or_Eat_From_It ()
    {
        // The only dish for this meal, so the menu has to use it.
        var created = await _admin.PostAsJsonAsync("/api/meal-of-the-day-types", new { name = $"Meal {Guid.NewGuid():N}"[..20] });
        var mealTypeId = (await Read<MealOfTheDayTypeDto>(created, HttpStatusCode.Created)).Id;
        var body = await api.NewDish($"Soup {Guid.NewGuid():N}", mealTypeId);
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", body), HttpStatusCode.Created);
        var url = $"/api/dishes/{dish.Id}";
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-01", mealOfTheDayTypes = new[] { mealTypeId },
            people = new[] { User(await ApiFixture.GetUserId(_someoneElse)) }
        }), HttpStatusCode.Created);

        // Being in the menu isn't enough: its calendar has to contain the dish.
        await Read<ProblemDetails>(await _someoneElse.GetAsync(url), HttpStatusCode.NotFound);
        await Read<MenuGetDto>(await _owner.PostAsync($"/api/menus/{menu.Id}/calendar", null), HttpStatusCode.OK);

        Assert.False((await Read<DishDto>(await _someoneElse.GetAsync(url), HttpStatusCode.OK)).CanChange);
        Assert.Equal((false, false), await Find(_someoneElse, dish));
        await Read<ProblemDetails>(await _editor.GetAsync(url), HttpStatusCode.NotFound);

        // They aren't told that a reviewer rejected the dish.
        var asked = await Read<DishDto>(await _owner.PostAsync($"{url}/approval-request", null), HttpStatusCode.OK);
        var rejected = await _admin.PostAsJsonAsync($"{url}/reject", new DishRejectDto("Too salty.", asked.Review!.RequestedAt));
        Assert.Equal(HttpStatusCode.NoContent, rejected.StatusCode);
        Assert.Equal("Rejected", (await _owner.GetFromJsonAsync<DishDto>(url))!.DishState);
        var seenInMenu = await Read<DishDto>(await _someoneElse.GetAsync(url), HttpStatusCode.OK);
        Assert.Equal((null, null), (seenInMenu.DishState, seenInMenu.Review));
        foreach (var refused in new[] { await _someoneElse.PutAsJsonAsync(url, WithId(body, dish.Id)), await _someoneElse.DeleteAsync(url) })
            Assert.Contains("by its owner or an administrator", (await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden)).Detail);

        Assert.Equal(HttpStatusCode.NoContent, (await _someoneElse.DeleteAsync($"/api/menus/{menu.Id}/people/1")).StatusCode);
        await Read<ProblemDetails>(await _someoneElse.GetAsync(url), HttpStatusCode.NotFound);

        // An older menu can contain the private dish of someone else. Its owner doesn't have to eat from it.
        var newOwnerId = await ApiFixture.GetUserId(_someoneElse);
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocDbContext>().Menus.Where(x => x.Id == menu.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(changed => changed.OwnerId, newOwnerId));
        Assert.False((await Read<DishDto>(await _someoneElse.GetAsync(url), HttpStatusCode.OK)).CanChange);
        await Read<ProblemDetails>(await _editor.GetAsync(url), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Menu_Should_Not_Be_Planned_From_Private_Dishes_Of_Others ()
    {
        // The only dish for this meal.
        var created = await _admin.PostAsJsonAsync("/api/meal-of-the-day-types", new { name = $"Meal {Guid.NewGuid():N}"[..20] });
        var mealTypeId = (await Read<MealOfTheDayTypeDto>(created, HttpStatusCode.Created)).Id;
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", await api.NewDish("Soup", mealTypeId)), HttpStatusCode.Created);
        var menu = await Read<MenuGetDto>(await _someoneElse.PostAsJsonAsync("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-01", mealOfTheDayTypes = new[] { mealTypeId }, people = new[] { User(_ownerId) }
        }), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}/calendar";

        // Neither because its owner eats from the menu, nor because an administrator can see the dish.
        foreach (var client in new[] { _someoneElse, _admin })
            Assert.Contains("Add a dish for these meals first: Meal", (await Read<ProblemDetails>(await client.PostAsync(url, null), HttpStatusCode.BadRequest)).Detail);

        await MakePublic(dish.Id);
        var planned = await Read<MenuGetDto>(await _someoneElse.PostAsync(url, null), HttpStatusCode.OK);
        Assert.Equal([dish.Id], planned.CalendarItems.SelectMany(x => x.MealOfTheDayTypeDtos).SelectMany(x => x.Dishes).Select(x => x.Id));
    }

    [Fact]
    public async Task Calendar_Should_Not_Open_Private_Dishes_Of_Others ()
    {
        var created = await _admin.PostAsJsonAsync("/api/meal-of-the-day-types", new { name = $"Meal {Guid.NewGuid():N}"[..20] });
        var mealTypeId = (await Read<MealOfTheDayTypeDto>(created, HttpStatusCode.Created)).Id;
        var secret = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", await api.NewDish("Secret", mealTypeId)), HttpStatusCode.Created);
        var soup = await Read<DishDto>(await _someoneElse.PostAsJsonAsync("/api/dishes", await api.NewDish("Soup", mealTypeId)), HttpStatusCode.Created);
        var menu = await Read<MenuGetDto>(await _someoneElse.PostAsJsonAsync("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-01", mealOfTheDayTypes = new[] { mealTypeId }, people = new[] { new { name = "Maria" } }
        }), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}/calendar";
        object Calendar (params object?[] meals) =>
            new
            {
                today = "2026-01-01",
                selectedDishes = new object?[] { null, new { date = "2026-01-01", dishId = secret.Id } },
                days = new[] { new { date = "2026-01-01", meals } }
            };
        object Lunch (Guid dishId) => new { mealOfTheDayTypeId = mealTypeId, dishes = new[] { dishId } };

        var refused = await Read<ProblemDetails>(await _someoneElse.PutAsJsonAsync(url, Calendar(Lunch(secret.Id))), HttpStatusCode.BadRequest);
        Assert.Equal("Some of these dishes are not available anymore. Shuffle again to replace them.", refused.Detail);
        await Read<ProblemDetails>(await _someoneElse.GetAsync($"/api/dishes/{secret.Id}"), HttpStatusCode.NotFound);

        // An incomplete calendar is refused too, and isn't an error of the server.
        foreach (var wrong in new[] { Calendar(), Calendar([null]) })
            foreach (var response in new[] { await _someoneElse.PutAsJsonAsync(url, wrong), await _someoneElse.PostAsJsonAsync($"{url}/shuffle", wrong) })
                Assert.Contains("The menu was changed", (await Read<ProblemDetails>(response, HttpStatusCode.BadRequest)).Detail);

        // The answer has no secret dish, although it was sent as a selected one.
        var proposal = await Read<CalendarItemDto[]>(await _someoneElse.PostAsJsonAsync($"{url}/shuffle", Calendar(Lunch(secret.Id))), HttpStatusCode.OK);
        Assert.Equal((soup.Id, "Soup"), Assert.Single(proposal.SelectMany(x => x.MealOfTheDayTypeDtos).SelectMany(x => x.Dishes).Select(x => (x.Id, x.Name))));
        Assert.Empty((await _someoneElse.GetFromJsonAsync<MenuGetDto>($"/api/menus/{menu.Id}"))!.CalendarItems);
        var saved = await Read<MenuGetDto>(await _someoneElse.PutAsJsonAsync(url, Calendar(Lunch(soup.Id))), HttpStatusCode.OK);
        Assert.Single(saved.CalendarItems);
    }

    [Fact]
    public async Task Starting_Dish_Should_Only_Be_Changed_With_The_Claim ()
    {
        var id = await api.FindStartingDish();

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
            await someoneElse.PostAsync($"{url}/calendar", null), await someoneElse.DeleteAsync(url),
            await someoneElse.PostAsJsonAsync($"{url}/calendar/shuffle", new { today = "2026-01-01" }),
            await someoneElse.PutAsJsonAsync($"{url}/calendar", new { today = "2026-01-01", days = Array.Empty<object>() })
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
        MenuPersonGetDto owner = new(1, _ownerId, _ownerEmail), maria = new(2, null, "Maria");
        MenuPersonGetDto linked = new(3, linkedId, "test-@example.com");
        var body = await NewMenu(User(_ownerId), new { name = "Maria" }, User(linkedId));
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}";
        Assert.Equal(3, menu.NumberOfPeople);
        Assert.Equal([owner, maria, linked], menu.People);

        var seen = await Read<MenuGetDto>(await _someoneElse.GetAsync(url), HttpStatusCode.OK);
        Assert.Equal([owner, maria, linked], seen.People);
        Assert.Equal((new UserNameDto(_ownerId, _ownerEmail), false), (seen.Owner, seen.CanChange));

        foreach (var refused in new[]
        {
            await _someoneElse.PutAsJsonAsync(url, WithId(body, menu.Id)), await _someoneElse.DeleteAsync(url),
            await _someoneElse.PostAsync($"{url}/calendar", null), await _someoneElse.DeleteAsync($"{url}/people/2"),
            await _someoneElse.PostAsJsonAsync($"{url}/calendar/shuffle", new { today = "2026-01-01" }),
            await _someoneElse.PutAsJsonAsync($"{url}/calendar", new { today = "2026-01-01", days = Array.Empty<object>() }),
            await _someoneElse.PostAsJsonAsync($"{url}/people", new { name = "Ivan" })
        })
            await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden);

        Assert.Equal(HttpStatusCode.NoContent, (await _someoneElse.DeleteAsync($"{url}/people/3")).StatusCode);
        await Read<ProblemDetails>(await _someoneElse.GetAsync(url), HttpStatusCode.NotFound);

        var added = await _owner.PostAsJsonAsync($"{url}/people", new { email = "test-@example.com" });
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
        var title = new MenuTitleDto { Id = menu.Id, Owner = new(_ownerId, _ownerEmail), StartDate = menu.StartDate, EndDate = menu.EndDate, Name = "Holiday" };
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
