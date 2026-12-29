using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Dishes;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the pages about dishes, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppDishTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());

    public Task InitializeAsync() => SignInNewUser(_app);

    public Task DisposeAsync() => _app.DisposeAsync().AsTask();

    private async Task SignInNewUser(IServiceProvider app)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);
        Assert.Null(await WebAppTests.SignIn(app, email, "Correct-horse-1"));
    }

    private static async Task<DishFormViewModel> OpenForm(IServiceProvider app, Guid? id = null)
    {
        var form = app.GetRequiredService<DishFormViewModel>();
        await form.LoadCommand.ExecuteAsync(id);
        return form;
    }

    private static async Task<DishViewModel> OpenDish(IServiceProvider app, Guid id)
    {
        var page = app.GetRequiredService<DishViewModel>();
        await page.LoadCommand.ExecuteAsync(id);
        return page;
    }

    private async Task<Guid> FindStartingDish()
    {
        var list = _app.GetRequiredService<DishListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        return list.Dishes.Single(x => x.Name == "Lentil soup").Id;
    }

    private static void Fill(DishFormViewModel form, IngredientViewModel row, string product, float quantity, string unit) =>
        (row.ProductName, row.Quantity, row.MeasureUnitId) = (product, quantity, form.MeasureUnits.Single(x => x.Name == unit).Id);

    private static async Task<DishFormViewModel> SaveNewDish(IServiceProvider app, string mealType = "Lunch")
    {
        var form = await OpenForm(app);
        (form.Name, form.Description, form.Servings) = (" Test soup ", "Boil.\nServe.", 3);
        form.MealTypes.Single(x => x.Name == mealType).IsChosen = true;
        Fill(form, form.Ingredients[0], "Lentils", 0.5f, "kg");
        form.AddIngredientCommand.Execute(null);
        Fill(form, form.Ingredients[1], "Salt", 1, "tsp");
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Null(form.SaveError);
        return form;
    }

    [Fact]
    public async Task User_Should_Open_A_Dish()
    {
        var page = await OpenDish(_app, await FindStartingDish());
        Assert.Null(page.Error);
        Assert.Equal("Lentil soup", page.Dish?.Name);
        Assert.Contains(page.Dish!.Ingredients, x => (x.Product.Name, x.Quantity, x.MeasureUnit.Name) == ("Lentils", 250, "g"));

        // Nothing of the dish before it may stay on the page.
        await page.LoadCommand.ExecuteAsync(Guid.NewGuid());
        Assert.StartsWith("This dish doesn't exist.", page.Error);
        Assert.Null(page.Dish);
    }

    [Fact]
    public async Task User_Should_Add_A_Dish_And_Change_It()
    {
        var id = (await SaveNewDish(_app)).SavedId!.Value;
        var dish = (await OpenDish(_app, id)).Dish!;
        Assert.Equal(("Test soup", "Boil.\nServe.", 3, true), (dish.Name, dish.Description, dish.ServingSize, dish.CanChange));
        Assert.Equal("Lunch", Assert.Single(dish.MealOfTheDayTypes).Name);

        var form = await OpenForm(_app, id);
        Assert.Equal(("Test soup", "Boil.\nServe.", 3), (form.Name, form.Description, form.Servings));
        Assert.Equal("Lunch", Assert.Single(form.MealTypes, x => x.IsChosen).Name);
        Assert.Equal(["Lentils", "Salt"], form.Ingredients.Select(x => x.ProductName).Order());

        // One ingredient stays with another quantity, one goes, one is new, and a row stays empty.
        form.Ingredients.Single(x => x.ProductName == "Lentils").Quantity = 0.75f;
        form.RemoveIngredientCommand.Execute(form.Ingredients.Single(x => x.ProductName == "Salt"));
        form.AddIngredientCommand.Execute(null);
        Fill(form, form.Ingredients[^1], " carrots ", 2, "pcs");
        form.AddIngredientCommand.Execute(null);
        foreach (var mealType in form.MealTypes)
            mealType.IsChosen = mealType.Name == "Dinner";
        form.Name = "Another soup";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Null(form.SaveError);
        Assert.Equal(id, form.SavedId);

        dish = (await OpenDish(_app, id)).Dish!;
        Assert.Equal("Another soup", dish.Name);
        Assert.Equal("Dinner", Assert.Single(dish.MealOfTheDayTypes).Name);
        Assert.Equal([("Carrots", 2f, "pcs"), ("Lentils", 0.75f, "kg")],
            dish.Ingredients.Select(x => (x.Product.Name, x.Quantity, x.MeasureUnit.Name)).Order());
    }

    [Fact]
    public async Task User_Should_Delete_A_Dish_After_Confirming()
    {
        var id = (await SaveNewDish(_app)).SavedId!.Value;
        var page = await OpenDish(_app, id);

        // Neither without the question, nor after answering it with no.
        await page.Deletion!.DeleteCommand.ExecuteAsync(null);
        page.Deletion!.AskCommand.Execute(null);
        Assert.True(page.Deletion!.IsConfirming);
        page.Deletion!.CancelCommand.Execute(null);
        await page.Deletion!.DeleteCommand.ExecuteAsync(null);
        Assert.False(page.Deletion!.IsDeleted);
        Assert.NotNull((await OpenDish(_app, id)).Dish);

        var secondPage = await OpenDish(_app, id);
        page.Deletion!.AskCommand.Execute(null);
        await page.Deletion!.DeleteCommand.ExecuteAsync(null);
        Assert.True(page.Deletion!.IsDeleted);
        Assert.Null(page.Deletion!.Error);
        Assert.Null((await OpenDish(_app, id)).Dish);

        // Still open in another tab.
        secondPage.Deletion!.AskCommand.Execute(null);
        await secondPage.Deletion!.DeleteCommand.ExecuteAsync(null);
        Assert.False(secondPage.Deletion!.IsDeleted);
        Assert.StartsWith("This dish doesn't exist.", secondPage.Deletion!.Error);
    }

    [Fact]
    public async Task Dish_In_A_Menu_Should_Not_Be_Deleted()
    {
        // The only dish for this meal, so the menu has to use it.
        var mealType = $"Meal {Guid.NewGuid():N}"[..20];
        var created = await api.CreateSignedInClient(Roles.Admin).PostAsJsonAsync("/api/meal-of-the-day-types", new { name = mealType });
        var mealTypeId = (await created.Content.ReadFromJsonAsync<MealOfTheDayTypeDto>())!.Id;
        var page = await OpenDish(_app, (await SaveNewDish(_app, mealType)).SavedId!.Value);

        var client = _app.GetRequiredService<ApiClient>();
        var menu = await client.PostAsync<MenuGetDto>("api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-02", people = new[] { new { name = "Maria" } }, mealOfTheDayTypes = new[] { mealTypeId }
        });
        Assert.True((await client.PostAsync($"api/menus/{menu.Value.Id}/calendar")).IsSuccess);

        page.Deletion!.AskCommand.Execute(null);
        await page.Deletion!.DeleteCommand.ExecuteAsync(null);
        Assert.Equal((false, false), (page.Deletion!.IsDeleted, page.Deletion!.IsConfirming));
        Assert.Equal("Dish can't be deleted, because it is used in 1 menu.", page.Deletion!.Error);

        // The old message is gone when people try again.
        Assert.True((await client.DeleteAsync($"api/menus/{menu.Value.Id}")).IsSuccess);
        page.Deletion!.AskCommand.Execute(null);
        Assert.Null(page.Deletion!.Error);
        await page.Deletion!.DeleteCommand.ExecuteAsync(null);
        Assert.True(page.Deletion!.IsDeleted);
    }

    [Fact]
    public async Task Mistakes_Should_Be_Explained()
    {
        var form = await OpenForm(_app);
        var row = Assert.Single(form.Ingredients);
        // In the order of the day, and not by name.
        Assert.Equal(["Breakfast", "Lunch", "Dinner"], form.MealTypes.Select(x => x.Name).Take(3));

        async Task<string?> Save()
        {
            await form.SaveCommand.ExecuteAsync(null);
            Assert.Null(form.SavedId);
            return form.SaveError;
        }

        Assert.Contains("must have a name", await Save());
        (form.Name, form.Description) = ("Test soup", "Boil.");
        Assert.Contains("at least one serving", await Save());
        form.Servings = 1000;
        Assert.Contains("more than 254 servings", await Save());
        form.Servings = 2;
        Assert.Contains("Choose at least one meal", await Save());
        form.MealTypes[0].IsChosen = true;
        Assert.Contains("Add at least one ingredient", await Save());

        row.ProductName = "Lentils";
        Assert.StartsWith("Fill in the product, quantity and unit", await Save());
        Fill(form, row, "Lentils", 0, "g");
        Assert.Contains("greater than zero", await Save());
        row.Quantity = 100;
        form.AddIngredientCommand.Execute(null);
        Fill(form, form.Ingredients[1], "LENTILS", 1, "kg");
        Assert.Contains("in the ingredients once", await Save());
    }

    [Fact]
    public async Task Unknown_Product_Should_Only_Be_Added_When_Asked()
    {
        var name = $"Product {Guid.NewGuid():N}"[..20];
        var form = await OpenForm(_app);
        (form.Name, form.Description, form.Servings) = ("Test soup", "Boil.", 2);
        form.MealTypes[0].IsChosen = true;
        Fill(form, form.Ingredients[0], $" {name} ", 1, "pcs");

        await form.SaveCommand.ExecuteAsync(null);
        Assert.StartsWith($"There is no product “{name}” yet.", form.SaveError);
        Assert.True(form.Ingredients[0].IsProductUnknown);
        Assert.Empty(await Type(_app, name));

        await form.AddProductCommand.ExecuteAsync(form.Ingredients[0]);
        Assert.Null(form.SaveError);
        Assert.False(form.Ingredients[0].IsProductUnknown);
        Assert.Equal([name], await Type(_app, name));
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(name, Assert.Single((await OpenDish(_app, form.SavedId!.Value)).Dish!.Ingredients).Product.Name);
    }

    [Fact]
    public async Task Dish_Of_Someone_Else_Should_Not_Open_In_The_Form()
    {
        var id = (await SaveNewDish(_app)).SavedId!.Value;
        await using var otherApp = WebAppTests.NewWebApp(api.CreateClient());
        await SignInNewUser(otherApp);

        var page = await OpenDish(otherApp, id);
        Assert.False(page.Dish!.CanChange);
        Assert.Null(page.Deletion);
        Assert.StartsWith("Only the owner", (await OpenForm(otherApp, id)).Error);
        Assert.StartsWith("Only the owner", (await OpenForm(_app, await FindStartingDish())).Error);
        Assert.StartsWith("This dish doesn't exist.", (await OpenForm(_app, Guid.NewGuid())).Error);
    }

    /// <summary>
    /// Types a text into a new row, without a pause between the letters.
    /// </summary>
    private static async Task<IEnumerable<string>> Type(IServiceProvider app, string text)
    {
        var row = (await OpenForm(app)).Ingredients[0];
        for (var length = 1; length <= text.Length; length++)
            row.ProductName = text[..length];
        await row.Search;
        return row.Suggestions.Select(x => x.Name);
    }

    [Fact]
    public async Task Products_Should_Only_Be_Searched_After_Typing_Stops()
    {
        var requests = new RequestLog();
        await using var app = WebAppTests.NewWebApp(api.CreateDefaultClient(new CookieContainerHandler(), requests));
        await SignInNewUser(app);

        Assert.Empty(await Type(app, "l"));
        Assert.DoesNotContain(requests.Urls, x => x.StartsWith("/api/products"));

        Assert.Contains("Lentils", await Type(app, "lent"));
        Assert.Equal(["/api/products/search?text=lent"], requests.Urls.Where(x => x.StartsWith("/api/products")));
    }

    [Fact]
    public async Task Product_Should_Be_Chosen_From_The_Suggestions_Or_Typed()
    {
        var row = (await OpenForm(_app)).Ingredients[0];
        row.ProductName = "lent";
        await row.Search;
        Assert.Null(row.Product);
        Assert.True(row.IsProductUnknown);

        row.Choose(row.Suggestions.Single(x => x.Name == "Lentils"));
        Assert.Equal(("Lentils", "Lentils", false), (row.ProductName, row.Product?.Name, row.IsProductUnknown));
        Assert.Empty(row.Suggestions);

        // Typing on means another product.
        row.ProductName = "Lentil";
        Assert.Null(row.Product);

        // Leaving the field at once, without waiting for the suggestions.
        row.ProductName = " salt ";
        await row.FindProductAsync();
        Assert.Equal(("Salt", "Salt"), (row.ProductName, row.Product?.Name));
    }

    private class RequestLog : DelegatingHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.PathAndQuery);
            return base.SendAsync(request, cancellationToken);
        }
    }
}
