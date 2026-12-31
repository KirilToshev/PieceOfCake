using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.DAL.Identity;
using System.Net;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class ApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateSignedInClient(Roles.Admin);

    private static string NewName () => Guid.NewGuid().ToString("N");

    private async Task<T> Read<T> (HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<string> ReadError (HttpResponseMessage response, HttpStatusCode expected)
    {
        var problem = await Read<ProblemDetails>(response, expected);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return problem.Detail!;
    }

    private async Task<T> Create<T> (string url, object body) =>
        await Read<T>(await _client.PostAsJsonAsync(url, body), HttpStatusCode.Created);

    [Theory]
    [InlineData("/api/products")]
    [InlineData("/api/measure-units")]
    [InlineData("/api/meal-of-the-day-types")]
    public async Task Named_Item_Should_Be_Created_Read_Updated_And_Deleted (string url)
    {
        var name = NewName();
        var created = await _client.PostAsJsonAsync(url, new { name });
        var item = await Read<IdNameDto<Guid>>(created, HttpStatusCode.Created);
        var itemUrl = $"{url}/{item.Id}";
        Assert.Equal(name, item.Name);
        Assert.Equal(itemUrl, created.Headers.Location!.AbsolutePath);
        Assert.Equal(item, await _client.GetFromJsonAsync<IdNameDto<Guid>>(itemUrl));
        Assert.Contains(item, (await _client.GetFromJsonAsync<IdNameDto<Guid>[]>(url))!);

        var changed = item with { Name = NewName() };
        Assert.Equal(changed, await Read<IdNameDto<Guid>>(await _client.PutAsJsonAsync(itemUrl, changed), HttpStatusCode.OK));
        Assert.Equal(changed, await _client.GetFromJsonAsync<IdNameDto<Guid>>(itemUrl));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(itemUrl)).StatusCode);
        await ReadError(await _client.GetAsync(itemUrl), HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/products")]
    [InlineData("/api/measure-units")]
    [InlineData("/api/meal-of-the-day-types")]
    [InlineData("/api/dishes")]
    [InlineData("/api/menus")]
    public async Task Missing_Item_Should_Return_Not_Found (string url)
    {
        var id = Guid.NewGuid();
        // Has the fields of every feature. Unknown ones are ignored.
        var body = new
        {
            id, name = NewName(), description = "Description", servingSize = 1,
            startDate = "2026-01-01", endDate = "2026-01-02", numberOfPeople = 1
        };

        Assert.Contains(id.ToString(), await ReadError(await _client.GetAsync($"{url}/{id}"), HttpStatusCode.NotFound));
        await ReadError(await _client.PutAsJsonAsync($"{url}/{id}", body), HttpStatusCode.NotFound);
        await ReadError(await _client.DeleteAsync($"{url}/{id}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invalid_Input_Should_Return_Bad_Request ()
    {
        var item = await Create<ProductGetDto>("/api/products", new { name = NewName() });

        await ReadError(await _client.PostAsJsonAsync("/api/products", new { name = item.Name }), HttpStatusCode.BadRequest);
        await ReadError(await _client.PutAsJsonAsync($"/api/products/{Guid.NewGuid()}", item), HttpStatusCode.BadRequest);
        await ReadError(await _client.PutAsJsonAsync($"/api/products/{item.Id}", item with { Name = "" }), HttpStatusCode.BadRequest);
        await Read<ProblemDetails>(await _client.PostAsJsonAsync("/api/products", new { name = (string?)null }), HttpStatusCode.BadRequest);
        await Read<ProblemDetails>(await _client.PostAsJsonAsync("/api/products", new { }), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Product_Should_Be_Found_By_A_Part_Of_Its_Name ()
    {
        var product = await Create<ProductGetDto>("/api/products", new { name = NewName() });

        var found = await _client.GetFromJsonAsync<IdNameDto<Guid>[]>($"/api/products/search?text={product.Name[1..].ToUpperInvariant()}");
        Assert.Equal((product.Id, product.Name), Assert.Single(found!.Select(x => (x.Id, x.Name))));
        Assert.Empty((await _client.GetFromJsonAsync<IdNameDto<Guid>[]>("/api/products/search"))!);
    }

    [Theory]
    [InlineData("en-US", "Product must have a name.")]
    [InlineData("bg-BG", "Продукт трябва да има име.")]
    [InlineData("bg", "Продукт трябва да има име.")]
    [InlineData("fr-FR", "Product must have a name.")]
    // The first language that we have.
    [InlineData("fr-FR,bg;q=0.9,en;q=0.8", "Продукт трябва да има име.")]
    [InlineData("en-GB,bg;q=0.9", "Product must have a name.")]
    public async Task Error_Should_Use_The_Requested_Language (string language, string expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/products") { Content = JsonContent.Create(new { name = "" }) };
        request.Headers.Add("Accept-Language", language);

        Assert.Contains(expected, await ReadError(await _client.SendAsync(request), HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Menu_Should_Be_Planned_From_New_Dish ()
    {
        var product = await Create<ProductGetDto>("/api/products", new { name = NewName() });
        var unit = await Create<MeasureUnitGetDto>("/api/measure-units", new { name = NewName() });
        var mealType = await Create<MealOfTheDayTypeDto>("/api/meal-of-the-day-types", new { name = NewName() });
        var people = new object[] { new { userId = await ApiFixture.GetUserId(_client) }, new { name = "Maria" } };
        var menu = await Create<MenuGetDto>("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-02", people, mealOfTheDayTypes = new[] { mealType.Id }
        });

        // An unknown meal type, too many days and too many people are refused.
        var unknownId = Guid.NewGuid();
        var error = await ReadError(await _client.PostAsJsonAsync("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-02", people, mealOfTheDayTypes = new[] { mealType.Id, unknownId }
        }), HttpStatusCode.BadRequest);
        Assert.Contains(unknownId.ToString(), error);
        await ReadError(await _client.PutAsJsonAsync($"/api/menus/{menu.Id}", new
        {
            id = menu.Id, startDate = "2026-01-01", endDate = "2026-02-01", numberOfPeople = 2, mealOfTheDayTypes = new[] { mealType.Id }
        }), HttpStatusCode.BadRequest);
        await ReadError(await _client.PutAsJsonAsync($"/api/menus/{menu.Id}", new
        {
            id = menu.Id, startDate = "2026-01-01", endDate = "2026-01-02", numberOfPeople = 21, mealOfTheDayTypes = new[] { mealType.Id }
        }), HttpStatusCode.BadRequest);

        // No dish fits the meal type yet.
        await ReadError(await _client.PostAsync($"/api/menus/{menu.Id}/calendar", null), HttpStatusCode.BadRequest);
        await ReadError(await _client.PostAsync($"/api/menus/{Guid.NewGuid()}/calendar", null), HttpStatusCode.NotFound);

        var dish = await Create<DishDto>("/api/dishes", new
        {
            name = "Soup", description = "Description", servingSize = 2,
            mealOfTheDayTypeIds = new[] { mealType.Id },
            ingredientsDtos = new[] { new { quantity = 1.5, measureUnitId = unit.Id, productId = product.Id } }
        });
        Assert.Equal((product.Id, product.Name), Assert.Single(dish.Ingredients.Select(x => (x.Product.Id, x.Product.Name))));

        await Read<MenuGetDto>(await _client.PostAsync($"/api/menus/{menu.Id}/calendar", null), HttpStatusCode.OK);

        var saved = await _client.GetFromJsonAsync<MenuGetDto>($"/api/menus/{menu.Id}");
        Assert.Equal(2, saved!.CalendarItems.Count());
        Assert.All(saved.CalendarItems, day => Assert.Equal(["Soup", "Soup"], Assert.Single(day.MealOfTheDayTypeDtos).Dishes.Select(x => x.Name)));

        foreach (var (language, url, expected) in new[]
        {
            ("en-US", $"dishes/{dish.Id}", "Dish can't be deleted, because it is used in 1 menu."),
            ("en-US", $"products/{product.Id}", "Product can't be deleted, because it is used in 1 dish."),
            ("bg-BG", $"meal-of-the-day-types/{mealType.Id}", "Тип хранене не може да се изтрие, защото се използва в 1 ястие и 1 меню.")
        })
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/{url}");
            request.Headers.Add("Accept-Language", language);
            Assert.Equal(expected, await ReadError(await _client.SendAsync(request), HttpStatusCode.Conflict));
        }

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/menus/{menu.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/dishes/{dish.Id}")).StatusCode);
    }

    [Fact]
    public async Task Starting_Dishes_Should_Only_Be_Found_By_Searching ()
    {
        Assert.Contains("Lentil soup", (await _client.GetFromJsonAsync<DishDto[]>("/api/dishes/search?text=TIL S"))!.Select(x => x.Name));
        Assert.DoesNotContain("Lentil soup", (await _client.GetFromJsonAsync<DishDto[]>("/api/dishes"))!.Select(x => x.Name));
        Assert.Empty((await _client.GetFromJsonAsync<DishDto[]>("/api/dishes/search"))!);
    }

    [Fact]
    public async Task OpenApi_Document_Should_Describe_All_Features ()
    {
        var document = await api.CreateClient().GetStringAsync("/openapi/v1.json");

        foreach (var url in new[] { "products", "measure-units", "meal-of-the-day-types", "dishes", "menus", "menus/{id}/calendar", "account", "account/login" })
            Assert.Contains($"\"/api/{url}\"", document);
    }

    [Theory]
    [InlineData("/swagger/index.html", "text/html")]
    [InlineData("/health", "text/plain")]
    public async Task Page_Should_Be_Served_Without_A_Login (string url, string contentType)
    {
        var response = await api.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Moving_A_Meal_Type_Should_Return_The_Whole_List ()
    {
        const string url = "/api/meal-of-the-day-types";
        var item = await Create<MealOfTheDayTypeDto>(url, new { name = NewName() });
        var before = await _client.GetFromJsonAsync<MealOfTheDayTypeDto[]>(url);
        Assert.Equal(item, before![^1]);

        var moved = await Read<MealOfTheDayTypeDto[]>(await _client.PutAsJsonAsync($"{url}/{item.Id}/position", new { position = before.Length - 1 }), HttpStatusCode.OK);

        Assert.Equal([.. before[..^2], item, before[^2]], moved);
        Assert.Equal(moved, await _client.GetFromJsonAsync<MealOfTheDayTypeDto[]>(url));
        await Read<ProblemDetails>(await _client.PutAsJsonAsync($"{url}/{item.Id}/position", new { }), HttpStatusCode.BadRequest);
        await ReadError(await _client.PutAsJsonAsync($"{url}/{Guid.NewGuid()}/position", new { position = 1 }), HttpStatusCode.NotFound);
    }
}
