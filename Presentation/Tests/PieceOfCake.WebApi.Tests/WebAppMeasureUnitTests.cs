using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.NamedItems;
using PieceOfCake.DAL.Identity;
using static PieceOfCake.WebApi.Tests.NamedItemExtensions;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the page with the measure units, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppMeasureUnitTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());

    public async Task InitializeAsync() =>
        Assert.Null(await WebAppTests.SignIn(_app, $"test-{Claims.CanEdit}@example.com", "Correct-horse-1"));

    public Task DisposeAsync() => _app.DisposeAsync().AsTask();

    private async Task<MeasureUnitListViewModel> OpenList(string search = "")
    {
        var list = _app.GetRequiredService<MeasureUnitListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        if (search.Length > 0)
            await Search(list, search);
        return list;
    }

    private static async Task Search(MeasureUnitListViewModel list, string text)
    {
        list.Search = text;
        Assert.Null(list.NewName);
        await list.Searching;
        Assert.Null(list.MeasureUnits.Error);
    }

    [Fact]
    public async Task Editor_Should_Manage_Measure_Units()
    {
        var list = await OpenList();
        Assert.True(list.MeasureUnits.Items.Count > 1);

        // The same name comes first, also when many others contain it.
        await Search(list, " G ");
        var used = list.MeasureUnits.Items[0];
        Assert.Equal(("g", true, null), (used.Name, used.CanChange, list.NewName));
        await used.Delete();
        Assert.False(used.Deletion.IsDeleted);
        Assert.Contains("can't be deleted, because it is used in", used.Deletion.Error);

        var name = UniqueName("New");
        await Search(list, name);
        Assert.Equal(name, list.NewName);
        await list.AddCommand.ExecuteAsync(null);
        var item = Assert.Single(list.MeasureUnits.Items);
        Assert.Equal((name, $"“{name}” is added.", null), (item.Name, list.Status, list.NewName));

        await item.Rename("G");
        Assert.Contains("already in use", item.Error);
        var changed = UniqueName("Changed");
        await item.Rename(changed);
        Assert.Equal((item.Id, changed), (Assert.Single((await OpenList(changed)).MeasureUnits.Items).Id, item.Name));

        await item.Delete();
        list.RemoveCommand.Execute(item);
        Assert.Equal($"“{changed}” is deleted.", list.Status);
        Assert.Empty(list.MeasureUnits.Items);
        Assert.Empty((await OpenList(changed)).MeasureUnits.Items);
    }

    [Fact]
    public async Task Refused_Measure_Unit_Should_Be_Explained()
    {
        var list = await OpenList(new string('x', 51));

        await list.AddCommand.ExecuteAsync(null);

        Assert.Contains("50", list.ActionError);
        Assert.Empty(list.MeasureUnits.Items);
        await Search(list, "");
        Assert.Null(list.ActionError);
        Assert.NotEmpty(list.MeasureUnits.Items);
    }
}
