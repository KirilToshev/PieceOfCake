using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.NamedItems;
using PieceOfCake.DAL.Identity;
using static PieceOfCake.WebApi.Tests.NamedItemExtensions;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the page with the products, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppProductTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _editor = WebAppTests.NewWebApp(api.CreateClient());
    private readonly ServiceProvider _user = WebAppTests.NewWebApp(api.CreateClient());
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    public async Task InitializeAsync()
    {
        Assert.Null(await WebAppTests.SignIn(_editor, $"test-{Claims.CanEdit}@example.com", "Correct-horse-1"));
        await api.RegisterAndLogin(_email);
        Assert.Null(await WebAppTests.SignIn(_user, _email, "Correct-horse-1"));
    }

    public async Task DisposeAsync()
    {
        await _editor.DisposeAsync();
        await _user.DisposeAsync();
    }

    private static async Task<ProductListViewModel> OpenList(IServiceProvider app, string search = "")
    {
        var list = app.GetRequiredService<ProductListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        if (search.Length > 0)
            await Search(list, search);
        return list;
    }

    private static async Task Search(ProductListViewModel list, string text)
    {
        list.Search = text;
        await list.Searching;
        Assert.Equal((null, null), (list.PrivateProducts.Error, list.PublicProducts.Error));
    }

    private static async Task<ProductViewModel> Add(ProductListViewModel list, string name)
    {
        await Search(list, name);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Null(list.ActionError);
        return All(list).First();
    }

    private static IEnumerable<ProductViewModel> All(ProductListViewModel list) => list.PrivateProducts.Items.Concat(list.PublicProducts.Items);

    private static IEnumerable<string> Names(PagedList<ProductViewModel> list) => list.Items.Select(x => x.Name);

    [Fact]
    public async Task Everyone_Should_Search_And_Add_Products()
    {
        var list = await OpenList(_user);
        Assert.Null(list.NewName);
        // Someone without private products only sees the public ones.
        Assert.Empty(list.PrivateProducts.Items);
        Assert.NotEmpty(list.PublicProducts.Items);
        Assert.All(list.PublicProducts.Items, x => Assert.Equal((false, false, null), (x.IsPrivate, x.CanChange, x.Note)));

        // A part of a name can be a new product, but the whole name can't.
        await Search(list, " LENTIL ");
        Assert.Contains("Lentils", Names(list.PublicProducts));
        Assert.Equal("LENTIL", list.NewName);
        await Search(list, " LENTILS ");
        Assert.Equal("Lentils", list.PublicProducts.Items[0].Name);
        Assert.Null(list.NewName);

        var name = UniqueName("Product");
        list.Search = $" {name} ";
        // It can be there already, so nobody can add it before the answer.
        Assert.Null(list.NewName);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Null(list.Status);
        await list.Searching;
        Assert.Empty(All(list));
        Assert.Equal(name, list.NewName);
        await list.AddCommand.ExecuteAsync(null);
        var product = Assert.Single(list.PrivateProducts.Items);
        Assert.Equal((name, true, true, true, null), (product.Name, product.IsPrivate, product.IsOwn, product.CanChange, product.Note));
        Assert.Equal(($"“{name}” is added.", null), (list.Status, list.NewName));

        await Search(list, "");
        Assert.Null(list.Status);
        Assert.Equal([name], Names(list.PrivateProducts));
        Assert.Contains("Butter", Names(list.PublicProducts));
    }

    [Fact]
    public async Task List_That_Is_Not_Fully_Loaded_Should_Still_Be_Right_After_Changes()
    {
        var part = Guid.NewGuid().ToString("N")[..8];
        var list = await OpenList(_user);
        foreach (var letter in "BCDEFGH")
            await Add(list, $"{letter} {part}");
        string Letters() => string.Concat(list.PrivateProducts.Items.Select(x => x.Name[0]));

        // Like the page after opening it: only five of them.
        await Search(list, "");
        Assert.Equal(("BCDEF", true), (Letters(), list.PrivateProducts.HasMore));
        var (first, last) = (list.PrivateProducts.Items[0], list.PrivateProducts.Items[4]);
        await first.Delete();
        list.RemoveCommand.Execute(first);
        Assert.Equal(($"“B {part}” is deleted.", "CDEF"), (list.Status, Letters()));
        await last.Rename($"Z {part}");
        Assert.Equal("CDEZ", Letters());

        // The renamed one is now also on the last page.
        await list.PrivateProducts.LoadMoreCommand.ExecuteAsync(null);
        Assert.Equal(("CDEZGH", false), (Letters(), list.PrivateProducts.HasMore));
        await Search(list, part);
        Assert.Equal("CDEGH", Letters()[..5]);
    }

    [Fact]
    public async Task Editor_Should_See_Whose_Private_Product_It_Is_And_Replace_It_By_A_Public_One()
    {
        var part = Guid.NewGuid().ToString("N")[..8];
        var (name, typo) = ($"Product {part}", $"Typo {part}");
        await Add(await OpenList(_user), name);
        await Add(await OpenList(_user), typo);

        var list = await OpenList(_editor, name);
        var ofOther = Assert.Single(list.PrivateProducts.Items);
        Assert.Equal((name, $"Owner: {_email}", true, false), (ofOther.Name, ofOther.Note, ofOther.CanChange, ofOther.IsOwn));
        Assert.Empty(list.PublicProducts.Items);

        // The name is only taken for the owner.
        Assert.Null((await OpenList(_user, name)).NewName);
        Assert.Equal(name, list.NewName);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Empty(list.PrivateProducts.Items);
        var product = Assert.Single(list.PublicProducts.Items);
        Assert.Equal((name, null, null), (product.Name, product.Note, list.NewName));

        // A public one with a new name replaces private ones too.
        await Search(list, part);
        Assert.Equal([typo], Names(list.PrivateProducts));
        product = Assert.Single(list.PublicProducts.Items);
        await product.Rename(typo);
        Assert.Null(product.Error);
        Assert.Empty(list.PrivateProducts.Items);

        // The owner now sees the public one, and can't change it.
        var seen = Assert.Single(All(await OpenList(_user, part)));
        Assert.Equal((product.Id, typo, false, false), (seen.Id, seen.Name, seen.IsPrivate, seen.CanChange));
    }

    [Fact]
    public async Task Refused_Product_Should_Be_Explained()
    {
        var list = await OpenList(_editor, new string('x', 51));
        await list.AddCommand.ExecuteAsync(null);
        Assert.Contains("50", list.ActionError);
        Assert.Null(list.Status);

        // Someone else adds the same product, after the search.
        var name = UniqueName("Product");
        await Search(list, name);
        Assert.Null(list.ActionError);
        await Add(await OpenList(_editor), name);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Contains("already in use", list.ActionError);
        Assert.Empty(All(list));
    }

    [Fact]
    public async Task Editor_Should_Change_A_Name()
    {
        var list = await OpenList(_editor);
        var (typo, name) = (UniqueName("Tomatos"), UniqueName("Tomatoes"));
        var item = await Add(list, typo);

        item.ChangeCommand.Execute(null);
        Assert.Equal((true, typo), (item.IsChanging, item.NewName));
        item.NewName = name;
        item.CancelCommand.Execute(null);
        Assert.Equal((false, typo), (item.IsChanging, item.Name));

        // What people typed stays in the field, next to the error.
        await item.Rename(" lentils ");
        Assert.Contains("already in use", item.Error);
        Assert.Equal((true, " lentils ", typo), (item.IsChanging, item.NewName, item.Name));
        await item.Rename(" ");
        Assert.Contains("must have a name", item.Error);

        await item.Rename($" {name} ");
        Assert.Null(item.Error);
        Assert.Equal((false, name), (item.IsChanging, item.Name));

        // The search was for the typo. The product stays until the next search.
        Assert.Same(item, Assert.Single(list.PublicProducts.Items));
        await Search(list, typo[..^1]);
        Assert.Empty(All(list));
        await Search(list, name);
        Assert.Equal(item.Id, Assert.Single(All(list)).Id);
    }

    [Fact]
    public async Task Editor_Should_Delete_A_Product_That_Is_Not_Used()
    {
        var name = UniqueName("Product");
        var list = await OpenList(_editor);
        var item = await Add(list, name);
        var sameItem = Assert.Single(All(await OpenList(_editor, name)));

        await item.Delete();
        Assert.True(item.Deletion.IsDeleted);
        list.RemoveCommand.Execute(item);
        Assert.Empty(All(list));
        Assert.Equal(($"“{name}” is deleted.", name), (list.Status, list.NewName));
        Assert.Empty(All(await OpenList(_editor, name)));

        // Still open in another tab.
        await sameItem.Delete();
        Assert.StartsWith($"“{name}” no longer exists.", sameItem.Deletion.Error);
        sameItem.ChangeCommand.Execute(null);
        Assert.Null(sameItem.Deletion.Error);
        await sameItem.Rename(UniqueName("Product"));
        Assert.StartsWith($"“{name}” no longer exists.", sameItem.Error);
    }

    [Fact]
    public async Task Product_In_A_Dish_Should_Not_Be_Deleted()
    {
        var item = (await OpenList(_editor, "Lentils")).PublicProducts.Items[0];

        await item.Delete();

        Assert.Equal(("Lentils", false), (item.Name, item.Deletion.IsDeleted));
        Assert.StartsWith("Product can't be deleted, because it is used in", item.Deletion.Error);
    }

    [Fact]
    public async Task List_Should_Explain_Why_It_Is_Empty()
    {
        await using var app = WebAppTests.NewWebApp(api.CreateClient());
        var list = app.GetRequiredService<ProductListViewModel>();

        await list.LoadCommand.ExecuteAsync(null);
        Assert.Equal("Sign in first.", list.Error);

        // Without an answer, nobody knows whether the name is free.
        list.Search = "Tahini";
        await list.Searching;
        Assert.Equal(("Sign in first.", null), (list.PublicProducts.Error, list.NewName));
    }
}
