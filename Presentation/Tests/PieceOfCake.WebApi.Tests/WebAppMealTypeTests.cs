using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.NamedItems;
using PieceOfCake.DAL.Identity;
using static PieceOfCake.WebApi.Tests.NamedItemExtensions;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the page with the meal types, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppMealTypeTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());

    public async Task InitializeAsync() =>
        Assert.Null(await WebAppTests.SignIn(_app, $"test-{Claims.CanEdit}@example.com", "Correct-horse-1"));

    public Task DisposeAsync() => _app.DisposeAsync().AsTask();

    private async Task<MealTypeListViewModel> OpenList()
    {
        var list = _app.GetRequiredService<MealTypeListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        return list;
    }

    private static async Task<NamedItemViewModel> Add(MealTypeListViewModel list, string name)
    {
        list.Search = name;
        Assert.Equal(name, list.NewName);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Equal((null, $"“{name}” is added.", null), (list.ActionError, list.Status, list.NewName));
        return Assert.Single(list.Items);
    }

    [Fact]
    public async Task Editor_Should_Manage_Meal_Types()
    {
        var list = await OpenList();
        list.Search = " LUNCH ";
        var used = list.Items.Single(x => x.Name == "Lunch");
        Assert.Null(list.NewName);
        await used.Delete();
        Assert.False(used.Deletion.IsDeleted);
        Assert.Contains("can't be deleted, because it is used in", used.Deletion.Error);

        var item = await Add(list, UniqueName("New"));
        await item.Rename("LUNCH");
        Assert.Contains("already in use", item.Error);
        var name = UniqueName("Changed");
        await item.Rename(name);
        Assert.Contains((await OpenList()).Items, x => (x.Id, x.Name) == (item.Id, name));

        await item.Delete();
        list.RemoveCommand.Execute(item);
        Assert.Equal($"“{name}” is deleted.", list.Status);
        Assert.Empty(list.Items);
        Assert.DoesNotContain((await OpenList()).Items, x => x.Id == item.Id);

        list.Search = new string('x', 51);
        await list.AddCommand.ExecuteAsync(null);
        Assert.Contains("50", list.ActionError);
    }

    [Fact]
    public async Task Editor_Should_Move_Meal_Types()
    {
        var list = await OpenList();
        Assert.Equal(["Breakfast", "Lunch", "Dinner"], list.Items.Take(3).Select(x => x.Name));
        var name = UniqueName("A snack");
        var item = await Add(list, name);
        Assert.False(list.CanMove);
        list.Search = "";
        Assert.True(list.CanMove);
        Assert.Same(item, list.Items[^1]);
        var count = list.Items.Count;

        // Someone else adds one meanwhile.
        var otherList = await OpenList();
        await Add(otherList, UniqueName("Late"));

        await list.MoveUpCommand.ExecuteAsync(item);
        Assert.Null(list.ActionError);
        Assert.Equal($"“{name}” is now number {count - 1} of {count + 1}.", list.Status);
        Assert.Equal((item, count + 1), (list.Items[count - 2], list.Items.Count));
        Assert.Equal(list.Items.Select(x => x.Id), (await OpenList()).Items.Select(x => x.Id));

        await list.MoveDownCommand.ExecuteAsync(item);
        Assert.Same(item, list.Items[count - 1]);

        // Deleted in another tab.
        await otherList.Items.Single(x => x.Name.StartsWith("Late")).Delete();
        var gone = list.Items.Single(x => x.Name.StartsWith("Late"));
        await list.MoveUpCommand.ExecuteAsync(gone);
        Assert.StartsWith($"“{gone.Name}” no longer exists.", list.ActionError);
        Assert.Null(list.Status);
    }
}
