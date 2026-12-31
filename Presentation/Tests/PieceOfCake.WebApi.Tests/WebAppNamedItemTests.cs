using Microsoft.Extensions.DependencyInjection;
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

    private async Task<(ServiceProvider App, string Email)> SignInNewUser()
    {
        var app = WebAppTests.NewWebApp(api.CreateClient());
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);
        Assert.Null(await WebAppTests.SignIn(app, email, "Correct-horse-1"));
        return (app, email);
    }

    [Fact]
    public async Task Private_And_Public_Products_Should_Be_In_Their_Own_Sections()
    {
        var (app, _) = await SignInNewUser();
        await using var disposal = app;
        var list = await OpenList(app);
        // Someone without private products only sees the other section.
        var section = Assert.Single(list.Groups);
        Assert.Equal(("Public", null), (section.Title, section.Help));
        Assert.All(section.Items, x => Assert.Equal((false, null), (x.CanChange, x.Note)));

        var name = UniqueName("Product");
        var item = await Add(list, name);
        Assert.Equal((true, null), (item.CanChange, item.Note));
        list.Search = "";
        Assert.Equal(["Private", "Public"], list.Groups.Select(x => x.Title));
        Assert.StartsWith("Only the owner", list.Groups[0].Help);
        Assert.Same(item, Assert.Single(list.Groups[0].Items));
        Assert.Contains(list.Groups[1].Items, x => x.Name == "Lentils");
        Assert.Equal(["Private", "Public"], (await OpenList(app)).Groups.Select(x => x.Title));

        await Rename(item, "Lentils");
        Assert.Contains("already in use", item.Error);
        await Rename(item, UniqueName("Product"));
        Assert.Null(item.Error);
        await Delete(item);
        Assert.True(item.Deletion.IsDeleted);
    }

    [Fact]
    public async Task Editor_Should_See_Whose_Private_Product_It_Is_And_Replace_It_By_A_Public_One()
    {
        var (app, email) = await SignInNewUser();
        await using var disposal = app;
        var (name, typo) = (UniqueName("Product"), UniqueName("Typo"));
        await Add(await OpenList(app), name);
        await Add(await OpenList(app), typo);

        var list = await OpenList(_app);
        list.Search = name;
        var ofOther = Assert.Single(Assert.Single(list.Groups).Items);
        Assert.Equal(("Private", $"Owner: {email}", true), (list.Groups[0].Title, ofOther.Note, ofOther.CanChange));

        // The name is only taken for the owner.
        Assert.Equal(name, list.NewName);
        await list.AddCommand.ExecuteAsync(null);
        var product = Assert.Single(list.Items);
        Assert.NotSame(ofOther, product);
        Assert.Equal(("Public", null, null), (Assert.Single(list.Groups).Title, product.Note, list.NewName));

        // A public one with a new name replaces private ones too.
        list.Search = "";
        Assert.Contains(list.Items, x => x.Name == typo);
        await Rename(product, typo);
        Assert.Null(product.Error);
        Assert.Equal([product], list.Items.Where(x => x.Name == typo));

        // The owner now sees the public one, and can't change it.
        var seen = (await OpenList(app)).Items.Single(x => x.Name == typo);
        Assert.Equal((product.Id, false), (seen.Id, seen.CanChange));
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
