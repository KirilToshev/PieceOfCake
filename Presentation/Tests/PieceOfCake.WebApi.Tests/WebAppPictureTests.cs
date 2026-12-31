using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Dishes;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The pictures in the form of a dish, against the real API. Shrinking a photo happens in the browser, so it isn't tested here.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppPictureTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());

    public async Task InitializeAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);
        Assert.Null(await WebAppTests.SignIn(_app, email, "Correct-horse-1"));
    }

    public Task DisposeAsync() => _app.DisposeAsync().AsTask();

    private static ChosenPicture NewPhoto(string name = "soup.jpg", long size = 1000, byte[]? data = null) =>
        new(name, size, () => Task.FromResult<byte[]?>(data ?? TestPictures.New()));

    private async Task<DishFormViewModel> OpenForm(Guid? id = null)
    {
        var form = _app.GetRequiredService<DishFormViewModel>();
        await form.LoadCommand.ExecuteAsync(id);
        Assert.Null(form.Error);
        return form;
    }

    private async Task<DishFormViewModel> FillForm()
    {
        var form = await OpenForm();
        (form.Name, form.Description, form.Servings) = ("Test soup", "Boil.", 3);
        form.MealTypes[0].IsChosen = true;
        (form.Ingredients[0].ProductName, form.Ingredients[0].Quantity, form.Ingredients[0].MeasureUnitId) = ("Salt", 1, form.MeasureUnits[0].Id);
        return form;
    }

    private static async Task<Guid> Save(DishFormViewModel form)
    {
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Null(form.SaveError);
        return form.SavedId!.Value;
    }

    [Fact]
    public async Task Pictures_Should_Be_Saved_With_The_Dish_In_The_Chosen_Order()
    {
        var form = await FillForm();
        await form.Pictures.AddAsync([NewPhoto("a.jpg"), NewPhoto("b.jpg"), NewPhoto("c.jpg")]);
        Assert.Empty(form.Pictures.Errors);
        var ids = form.Pictures.Ids.ToArray();
        Assert.Equal(3, ids.Length);

        form.Pictures.MoveUp(ids[2]);
        Assert.Equal("The picture is now number 2 of 3.", form.Pictures.Notice);
        form.Pictures.MoveDown(ids[0]);
        Assert.Equal([ids[2], ids[0], ids[1]], form.Pictures.Ids);
        // There is no place above the first one and below the last one.
        form.Pictures.MoveUp(ids[2]);
        form.Pictures.MoveDown(ids[1]);
        Assert.Equal([ids[2], ids[0], ids[1]], form.Pictures.Ids);
        form.Pictures.Remove(ids[0]);
        Assert.Equal("The picture is removed. Pictures left: 2.", form.Pictures.Notice);
        var id = await Save(form);

        var page = _app.GetRequiredService<DishViewModel>();
        await page.LoadCommand.ExecuteAsync(id);
        Assert.Equal([ids[2], ids[1]], page.Dish!.PictureIds);

        form = await OpenForm(id);
        Assert.Equal([ids[2], ids[1]], form.Pictures.Ids);
        form.Pictures.Remove(ids[2]);
        Assert.Equal(id, await Save(form));
        await page.LoadCommand.ExecuteAsync(id);
        Assert.Equal([ids[1]], page.Dish!.PictureIds);
    }

    [Fact]
    public async Task Photos_That_Do_Not_Work_Should_Be_Explained_And_The_Others_Added()
    {
        var pictures = (await OpenForm()).Pictures;

        await pictures.AddAsync(
        [
            NewPhoto(), NewPhoto("huge.jpg", 15 * 1024 * 1024 + 1), new("notes.txt", 10, () => Task.FromResult<byte[]?>(null)),
            NewPhoto("broken.jpg", data: [1, 2, 3]), NewPhoto(size: 15 * 1024 * 1024)
        ]);

        Assert.Equal(2, pictures.Ids.Count);
        Assert.Equal(
            [
                "“huge.jpg” is larger than 15 MB.", "“notes.txt” can't be opened as a picture. Choose a JPEG, PNG or WebP file.",
                "broken.jpg: This picture can't be used. Choose another one."
            ],
            pictures.Errors);

        await pictures.AddAsync([NewPhoto(), NewPhoto(), NewPhoto(), NewPhoto()]);
        Assert.Equal((PictureLimits.MaxPictures, false), (pictures.Ids.Count, pictures.CanAdd));
        Assert.Equal(["A dish can have up to 5 pictures, so not all of them were added."], pictures.Errors);
        pictures.Remove(pictures.Ids[0]);
        Assert.Equal((true, 0), (pictures.CanAdd, pictures.Errors.Count));
    }

    [Fact]
    public async Task Dish_Should_Not_Be_Saved_During_An_Upload()
    {
        var form = await FillForm();
        var photo = new TaskCompletionSource<byte[]?>();
        var upload = form.Pictures.AddAsync([new ChosenPicture("slow.jpg", 1000, () => photo.Task)]);
        Assert.Equal((true, false), (form.Pictures.IsUploading, form.Pictures.CanAdd));

        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(("Uploading…", null), (form.SaveError, form.SavedId));

        photo.SetResult(TestPictures.New());
        await upload;
        Assert.False(form.Pictures.IsUploading);
        await Save(form);
    }
}
