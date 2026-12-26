using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.DishFeature.Dtos;
using PieceOfCake.Application.IngredientFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class OwnersTests(ApiFixture api) : IAsyncLifetime
{
    private readonly string _ownerEmail = $"{Guid.NewGuid():N}@example.com";
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _someoneElse = api.CreateSignedInClient(ApiFixture.NoRole);
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    public async Task InitializeAsync ()
    {
        var token = await api.RegisterAndLogin(_ownerEmail);
        _owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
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

    private static object WithId (object body, Guid id)
    {
        var json = System.Text.Json.JsonSerializer.SerializeToNode(body)!;
        json["id"] = id;
        return json;
    }

    [Fact]
    public async Task Dish_Should_Only_Be_Changed_By_Its_Owner_Or_An_Administrator ()
    {
        var body = await NewDish();
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", body), HttpStatusCode.Created);
        var url = $"/api/dishes/{dish.Id}";
        var update = WithId(body, dish.Id);

        Assert.True((await _owner.GetFromJsonAsync<DishDto>(url))!.CanChange);
        Assert.False((await _someoneElse.GetFromJsonAsync<DishDto>(url))!.CanChange);
        Assert.True((await _admin.GetFromJsonAsync<DishDto>(url))!.CanChange);

        foreach (var refused in new[] { await _someoneElse.PutAsJsonAsync(url, update), await _someoneElse.DeleteAsync(url) })
            Assert.Contains("by its owner", (await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden)).Detail);

        await Read<DishDto>(await _owner.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        await Read<DishDto>(await _admin.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        // The owner stays the same when an administrator changes the dish.
        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Starting_Dish_Should_Only_Be_Changed_By_An_Administrator ()
    {
        var id = (await _owner.GetFromJsonAsync<DishDto[]>("/api/dishes"))!.First(x => x.Name == "Lentil soup").Id;

        await Read<ProblemDetails>(await _owner.DeleteAsync($"/api/dishes/{id}"), HttpStatusCode.Forbidden);
        Assert.True((await _admin.GetFromJsonAsync<DishDto>($"/api/dishes/{id}"))!.CanChange);
    }

    [Fact]
    public async Task Menu_Should_Look_Missing_To_Others ()
    {
        var mealType = (await _owner.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types"))!.First(x => x.Name == "Lunch").Id;
        var body = new { startDate = "2026-01-01", endDate = "2026-01-02", numberOfPeople = 2, mealOfTheDayTypes = new[] { mealType } };
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}";
        var update = WithId(body, menu.Id);

        foreach (var refused in new[]
        {
            await _someoneElse.GetAsync(url), await _someoneElse.PutAsJsonAsync(url, update),
            await _someoneElse.PostAsync($"{url}/calendar", null), await _someoneElse.DeleteAsync(url)
        })
            await Read<ProblemDetails>(refused, HttpStatusCode.NotFound);
        Assert.DoesNotContain(menu.Id, (await _someoneElse.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!.Select(x => x.Id));

        Assert.Equal([menu.Id], (await _owner.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!.Select(x => x.Id));
        await Read<MenuGetDto>(await _owner.PutAsJsonAsync(url, update), HttpStatusCode.OK);
        await Read<MenuGetDto>(await _owner.PostAsync($"{url}/calendar", null), HttpStatusCode.OK);

        Assert.Contains(menu.Id, (await _admin.GetFromJsonAsync<MenuGetDto[]>("/api/menus"))!.Select(x => x.Id));
        await Read<MenuGetDto>(await _admin.GetAsync(url), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Linked_Person_Should_See_The_Menu_And_Be_Able_To_Leave ()
    {
        var mealType = (await _owner.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types"))!.First(x => x.Name == "Lunch").Id;
        var body = new { startDate = "2026-01-01", endDate = "2026-01-02", numberOfPeople = 2, mealOfTheDayTypes = new[] { mealType } };
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);
        var url = $"/api/menus/{menu.Id}";
        MenuPersonGetDto owner = new(1, _ownerEmail), linked = new(2, "test-@example.com");
        Assert.Equal([owner], menu.People);

        var link = await _owner.PostAsJsonAsync($"{url}/people/link", new { emails = new[] { linked.Email } });
        Assert.Equal([owner, linked], (await Read<MenuGetDto>(link, HttpStatusCode.OK)).People);

        var seen = await Read<MenuGetDto>(await _someoneElse.GetAsync(url), HttpStatusCode.OK);
        Assert.Equal([owner, linked], seen.People);
        Assert.False(seen.CanChange);

        foreach (var refused in new[]
        {
            await _someoneElse.PutAsJsonAsync(url, WithId(body, menu.Id)), await _someoneElse.DeleteAsync(url),
            await _someoneElse.PostAsync($"{url}/calendar", null),
            await _someoneElse.PostAsJsonAsync($"{url}/people/link", new { emails = new[] { linked.Email } }),
            await _someoneElse.PostAsJsonAsync($"{url}/people/unlink", new { emails = new[] { owner.Email } })
        })
            await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden);

        var leave = await _someoneElse.PostAsJsonAsync($"{url}/people/unlink", new { emails = new[] { linked.Email } });
        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        await Read<ProblemDetails>(await _someoneElse.GetAsync(url), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task People_Who_Can_Not_Be_Linked_Should_Be_Refused ()
    {
        var mealType = (await _owner.GetFromJsonAsync<MealOfTheDayTypeDto[]>("/api/meal-of-the-day-types"))!.First(x => x.Name == "Lunch").Id;
        var body = new { startDate = "2026-01-01", endDate = "2026-01-02", numberOfPeople = 2, mealOfTheDayTypes = new[] { mealType } };
        var menu = await Read<MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", body), HttpStatusCode.Created);

        const string linked = "test-@example.com", other = "test-reviewer@example.com";
        foreach (var (emails, error) in new (string?[]?, string?)[]
        {
            ([linked, other], "Places: 2, free: 1"), ([linked, "unknown@example.com"], "address unknown@example.com."),
            ([null], "no account"), (null, null)
        })
        {
            var refused = await _owner.PostAsJsonAsync($"/api/menus/{menu.Id}/people/link", new { emails });
            var problem = await Read<ProblemDetails>(refused, HttpStatusCode.BadRequest);
            if (error is not null)
                Assert.Contains(error, problem.Detail);
        }

        Assert.Single((await _owner.GetFromJsonAsync<MenuGetDto>($"/api/menus/{menu.Id}"))!.People);
    }
}
