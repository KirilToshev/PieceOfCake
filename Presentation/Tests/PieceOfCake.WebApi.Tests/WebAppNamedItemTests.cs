using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.NamedItems;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the pages for everything that only has a name, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppNamedItemTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());

    public async Task InitializeAsync() =>
        Assert.Null(await WebAppTests.SignIn(_app, $"test-{Claims.CanEdit}@example.com", "Correct-horse-1"));

    public Task DisposeAsync() => _app.DisposeAsync().AsTask();

    private static string UniqueName(string start) => $"{start} {Guid.NewGuid():N}"[..20];

    private static Task<NamedItemListViewModel> OpenList(IServiceProvider app) => OpenList(app, typeof(ProductListViewModel));

    private static async Task<NamedItemListViewModel> OpenList(IServiceProvider app, Type type)
    {
        var list = (NamedItemListViewModel)app.GetRequiredService(type);
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        return list;
    }

    private static async Task<NamedItemViewModel> Add(NamedItemListViewModel list, string name)
    {
        list.Search = name;
        await list.AddCommand.ExecuteAsync(null);
        Assert.Null(list.ActionError);
        return Assert.Single(list.Items);
    }

    private static async Task Rename(NamedItemViewModel item, string name)
    {
        if (!item.IsChanging)
            item.ChangeCommand.Execute(null);
        item.NewName = name;
        await item.SaveCommand.ExecuteAsync(null);
    }

    private static async Task Delete(NamedItemViewModel item)
    {
        item.Deletion.AskCommand.Execute(null);
        await item.Deletion.DeleteCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Everyone_Should_Search_And_Add_Products()
    {
        await using var app = WebAppTests.NewWebApp(api.CreateClient());
        Assert.Null(await WebAppTests.SignIn(app, $"test-{ApiFixture.NoClaims}@example.com", "Correct-horse-1"));
        var list = await OpenList(app);

        Assert.False(list.CanEdit);
        Assert.Null(list.NewName);
        Assert.True(list.Items.Count > 1);
        Assert.Equal(list.Items.Select(x => x.Name).Order(StringComparer.CurrentCulture), list.Items.Select(x => x.Name));

        // A part of a name can be a new product, but the whole name can't.
        list.Search = " LENTIL ";
        Assert.Contains(list.Items, x => x.Name == "Lentils");
        Assert.Equal("LENTIL", list.NewName);
        list.Search = " LENTILS ";
        Assert.Contains(list.Items, x => x.Name == "Lentils");
        Assert.Null(list.NewName);

        var name = UniqueName("Product");
        list.Search = $" {name} ";
        Assert.Empty(list.Items);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Equal(name, Assert.Single(list.Items).Name);
        Assert.Equal($"“{name}” is added.", list.Status);
        Assert.Null(list.NewName);
        Assert.Contains((await OpenList(app)).Items, x => x.Name == name);

        list.Search = "";
        Assert.Null(list.Status);
        Assert.Contains(list.Items, x => x.Name == name);
    }

    [Fact]
    public async Task Refused_Product_Should_Be_Explained()
    {
        var list = await OpenList(_app);
        list.Search = new string('x', 51);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Contains("50", list.ActionError);
        Assert.Null(list.Status);

        // Someone else adds the same product, after this list was loaded.
        var name = UniqueName("Product");
        await Add(await OpenList(_app), name);
        list.Search = name;
        Assert.Null(list.ActionError);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Contains("already in use", list.ActionError);
        Assert.Empty(list.Items);
    }

    [Fact]
    public async Task Editor_Should_Change_A_Name()
    {
        var list = await OpenList(_app);
        Assert.True(list.CanEdit);
        var (typo, name) = (UniqueName("Tomatos"), UniqueName("Tomatoes"));
        var item = await Add(list, typo);

        item.ChangeCommand.Execute(null);
        Assert.Equal((true, typo), (item.IsChanging, item.NewName));
        item.NewName = name;
        item.CancelCommand.Execute(null);
        Assert.Equal((false, typo), (item.IsChanging, item.Name));

        // What people typed stays in the field, next to the error.
        await Rename(item, " lentils ");
        Assert.Contains("already in use", item.Error);
        Assert.Equal((true, " lentils ", typo), (item.IsChanging, item.NewName, item.Name));
        await Rename(item, " ");
        Assert.Contains("must have a name", item.Error);

        await Rename(item, $" {name} ");
        Assert.Null(item.Error);
        Assert.Equal((false, name), (item.IsChanging, item.Name));
        Assert.Contains((await OpenList(_app)).Items, x => (x.Id, x.Name) == (item.Id, name));

        // The search was for the typo. The product stays until the next search.
        Assert.Same(item, Assert.Single(list.Items));
        list.Search = "Tomatos";
        Assert.DoesNotContain(item, list.Items);
        list.Search = "Tomatoes";
        Assert.Contains(item, list.Items);
    }

    [Fact]
    public async Task Editor_Should_Delete_A_Product_That_Is_Not_Used()
    {
        var name = UniqueName("Product");
        var list = await OpenList(_app);
        var item = await Add(list, name);
        var otherList = await OpenList(_app);
        otherList.Search = name;
        var sameItem = Assert.Single(otherList.Items);

        await Delete(item);
        Assert.True(item.Deletion.IsDeleted);
        list.RemoveCommand.Execute(item);
        Assert.Empty(list.Items);
        Assert.Equal($"“{name}” is deleted.", list.Status);
        Assert.Equal(name, list.NewName);
        Assert.DoesNotContain((await OpenList(_app)).Items, x => x.Name == name);

        // Still open in another tab.
        await Delete(sameItem);
        Assert.StartsWith($"“{name}” no longer exists.", sameItem.Deletion.Error);
        sameItem.ChangeCommand.Execute(null);
        Assert.Null(sameItem.Deletion.Error);
        await Rename(sameItem, UniqueName("Product"));
        Assert.StartsWith($"“{name}” no longer exists.", sameItem.Error);
    }

    [Fact]
    public async Task Product_In_A_Dish_Should_Not_Be_Deleted()
    {
        var list = await OpenList(_app);
        var item = list.Items.Single(x => x.Name == "Lentils");

        await Delete(item);

        Assert.False(item.Deletion.IsDeleted);
        Assert.StartsWith("Product can't be deleted, because it is used in", item.Deletion.Error);
        Assert.Contains((await OpenList(_app)).Items, x => x.Name == "Lentils");
    }

    /// <summary>
    /// The logic is the same as for products, but each list has its own address in the API.
    /// </summary>
    [Theory]
    [InlineData(typeof(MealTypeListViewModel), "Lunch")]
    [InlineData(typeof(MeasureUnitListViewModel), "g")]
    public async Task Editor_Should_Manage_The_Other_Lists(Type type, string usedName)
    {
        var list = await OpenList(_app, type);
        var used = list.Items.Single(x => x.Name == usedName);
        await Delete(used);
        Assert.False(used.Deletion.IsDeleted);
        Assert.Contains("can't be deleted, because it is used in", used.Deletion.Error);

        var item = await Add(list, UniqueName("New"));
        await Rename(item, usedName.ToUpperInvariant());
        Assert.Contains("already in use", item.Error);
        var name = UniqueName("Changed");
        await Rename(item, name);
        Assert.Contains((await OpenList(_app, type)).Items, x => (x.Id, x.Name) == (item.Id, name));

        await Delete(item);
        Assert.True(item.Deletion.IsDeleted);
        Assert.DoesNotContain((await OpenList(_app, type)).Items, x => x.Id == item.Id);
    }

    [Fact]
    public async Task List_Should_Explain_Why_It_Is_Empty()
    {
        await using var app = WebAppTests.NewWebApp(api.CreateClient());
        var list = app.GetRequiredService<ProductListViewModel>();

        await list.LoadCommand.ExecuteAsync(null);

        Assert.Equal("Sign in first.", list.Error);
        Assert.False(list.CanEdit);
    }

    [Fact]
    public async Task Editor_Should_Move_Meal_Types()
    {
        var list = await OpenList(_app, typeof(MealTypeListViewModel));
        Assert.Equal(["Breakfast", "Lunch", "Dinner"], list.Items.Take(3).Select(x => x.Name));
        var name = UniqueName("A snack");
        var item = await Add(list, name);
        Assert.False(list.CanMove);
        list.Search = "";
        Assert.True(list.CanMove);
        Assert.Same(item, list.Items[^1]);
        var count = list.Items.Count;

        // Someone else adds one meanwhile.
        var otherList = await OpenList(_app, typeof(MealTypeListViewModel));
        await Add(otherList, UniqueName("Late"));

        await list.MoveUpCommand.ExecuteAsync(item);
        Assert.Null(list.ActionError);
        Assert.Equal($"“{name}” is now number {count - 1} of {count + 1}.", list.Status);
        Assert.Equal((item, count + 1), (list.Items[count - 2], list.Items.Count));
        Assert.Equal(list.Items.Select(x => x.Id), (await OpenList(_app, typeof(MealTypeListViewModel))).Items.Select(x => x.Id));

        await list.MoveDownCommand.ExecuteAsync(item);
        Assert.Same(item, list.Items[count - 1]);

        // Deleted in another tab.
        await Delete(otherList.Items.Single(x => x.Name.StartsWith("Late")));
        var gone = list.Items.Single(x => x.Name.StartsWith("Late"));
        await list.MoveUpCommand.ExecuteAsync(gone);
        Assert.StartsWith($"“{gone.Name}” no longer exists.", list.ActionError);
        Assert.Null(list.Status);
    }

    [Fact]
    public async Task Products_Should_Be_Sorted_By_Name() => Assert.False((await OpenList(_app)).CanMove);
}
