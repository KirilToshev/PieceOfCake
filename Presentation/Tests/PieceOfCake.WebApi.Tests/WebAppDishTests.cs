using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Dishes;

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

    private static async Task<DishFormViewModel> SaveNewDish(IServiceProvider app)
    {
        var form = await OpenForm(app);
        (form.Name, form.Description, form.Servings) = (" Test soup ", "Boil.\nServe.", 3);
        form.MealTypes.Single(x => x.Name == "Lunch").IsChosen = true;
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
    public async Task Mistakes_Should_Be_Explained()
    {
        var form = await OpenForm(_app);
        var row = Assert.Single(form.Ingredients);

        async Task<string?> Save()
        {
            await form.SaveCommand.ExecuteAsync(null);
            Assert.Null(form.SavedId);
            return form.SaveError;
        }

        Assert.Contains("must have name", await Save());
        (form.Name, form.Description) = ("Test soup", "Boil.");
        Assert.Contains("at least one or more servings", await Save());
        form.Servings = 1000;
        Assert.Contains("more than 254 servings", await Save());
        form.Servings = 2;
        Assert.Contains("(Breakfast, Lunch, Dinner, etc...)", await Save());
        form.MealTypes[0].IsChosen = true;
        Assert.Contains("at least one or more ingredients", await Save());

        row.ProductName = "Lentils";
        Assert.StartsWith("Fill in the product, quantity and unit", await Save());
        Fill(form, row, "Lentils", 0, "g");
        Assert.Contains("grater than zero", await Save());
        row.Quantity = 100;
        form.AddIngredientCommand.Execute(null);
        Fill(form, form.Ingredients[1], "LENTILS", 1, "kg");
        Assert.Contains("no product duplicates", await Save());
    }

    [Fact]
    public async Task Unknown_Product_Should_Only_Be_Added_When_Asked()
    {
        var name = $"Product {Guid.NewGuid():N}"[..20];
        var form = await OpenForm(_app);
        (form.Name, form.Description, form.Servings) = ("Test soup", "Boil.", 2);
        form.MealTypes[0].IsChosen = true;
        Fill(form, form.Ingredients[0], $" {name} ", 1, "pcs");

        Assert.True(form.Ingredients[0].IsProductUnknown);
        await form.SaveCommand.ExecuteAsync(null);
        Assert.StartsWith($"There is no product “{name}” yet.", form.SaveError);
        Assert.DoesNotContain((await OpenForm(_app)).Products, x => x.Name == name);

        var changes = new List<string?>();
        form.Ingredients[0].PropertyChanged += (_, x) => changes.Add(x.PropertyName);
        await form.AddProductCommand.ExecuteAsync(form.Ingredients[0]);
        Assert.Null(form.SaveError);
        Assert.False(form.Ingredients[0].IsProductUnknown);
        Assert.Contains(nameof(IngredientViewModel.IsProductUnknown), changes);
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(name, Assert.Single((await OpenDish(_app, form.SavedId!.Value)).Dish!.Ingredients).Product.Name);
    }

    [Fact]
    public async Task Dish_Of_Someone_Else_Should_Not_Open_In_The_Form()
    {
        var id = (await SaveNewDish(_app)).SavedId!.Value;
        await using var otherApp = WebAppTests.NewWebApp(api.CreateClient());
        await SignInNewUser(otherApp);

        Assert.False((await OpenDish(otherApp, id)).Dish!.CanChange);
        Assert.StartsWith("Only the owner", (await OpenForm(otherApp, id)).Error);
        Assert.StartsWith("Only the owner", (await OpenForm(_app, await FindStartingDish())).Error);
        Assert.StartsWith("This dish doesn't exist.", (await OpenForm(_app, Guid.NewGuid())).Error);
    }
}
