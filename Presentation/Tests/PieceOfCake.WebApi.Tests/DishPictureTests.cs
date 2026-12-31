using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.DAL.Identity;
using SkiaSharp;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Uploading pictures, putting them in a dish, and who can see them.
/// </summary>
[Collection(ApiCollection.Name)]
public class DishPictureTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _reviewer = api.CreateSignedInClient(Claims.CanReview);
    private readonly HttpClient _editor = api.CreateSignedInClient(Claims.CanEdit);
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    // A new user for each test, because nobody may upload too many pictures in an hour.
    public async Task InitializeAsync () => _owner.DefaultRequestHeaders.Authorization =
        new("Bearer", (await api.RegisterAndLogin($"{Guid.NewGuid():N}@example.com")).AccessToken);

    public Task DisposeAsync () => Task.CompletedTask;

    private static async Task<T> Read<T> (HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static Task<HttpResponseMessage> TryUpload (HttpClient client, byte[] data) => client.PostAsJsonAsync("/api/pictures", new { data });

    private static async Task<Guid> Upload (HttpClient client, byte[]? data = null) =>
        (await Read<DishPictureDto>(await TryUpload(client, data ?? TestPictures.New()), HttpStatusCode.Created)).Id;

    private static async Task<HttpStatusCode> Open (HttpClient client, Guid id) => (await client.GetAsync($"/api/pictures/{id}/small")).StatusCode;

    private async Task<DishDto> AddDish (HttpClient client) =>
        await Read<DishDto>(await client.PostAsJsonAsync("/api/dishes", await api.NewDish($"Soup {Guid.NewGuid():N}")), HttpStatusCode.Created);

    private static Task<HttpResponseMessage> TrySetPictures (HttpClient client, DishDto dish, params Guid[]? pictureIds) =>
        client.PutAsJsonAsync($"/api/dishes/{dish.Id}", new
        {
            dish.Id, dish.Name, dish.Description, dish.ServingSize,
            mealOfTheDayTypeIds = dish.MealOfTheDayTypes.Select(x => x.Id),
            ingredientsDtos = dish.Ingredients.Select(x => new { x.Quantity, measureUnitId = x.MeasureUnit.Id, productId = x.Product.Id }),
            pictureIds
        });

    private static async Task<DishDto> SetPictures (HttpClient client, DishDto dish, params Guid[]? pictureIds) =>
        await Read<DishDto>(await TrySetPictures(client, dish, pictureIds));

    private async Task Publish (DishDto dish)
    {
        var asked = await Read<DishDto>(await _owner.PostAsync($"/api/dishes/{dish.Id}/approval-request", null));
        var approved = await _reviewer.PostAsJsonAsync($"/api/dishes/{dish.Id}/approve", new { asked.Review!.RequestedAt });
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);
    }

    [Theory]
    [InlineData(1600, 1200, 400, 300)]
    [InlineData(800, 1600, 200, 400)]
    // Never larger than it was.
    [InlineData(300, 200, 300, 200)]
    [InlineData(1600, 1, 400, 1)]
    public async Task Picture_Should_Be_Stored_In_Two_Sizes_Without_The_Location (int width, int height, int smallWidth, int smallHeight)
    {
        var photo = TestPictures.AddLocation(TestPictures.New(width, height));
        Assert.Contains(TestPictures.Location, Encoding.Latin1.GetString(photo));

        var uploaded = await TryUpload(_owner, photo);
        var id = (await Read<DishPictureDto>(uploaded, HttpStatusCode.Created)).Id;
        Assert.Equal($"/api/pictures/{id}", uploaded.Headers.Location!.AbsolutePath);

        foreach (var (url, expected) in new[] { ($"/api/pictures/{id}", (width, height)), ($"/api/pictures/{id}/small", (smallWidth, smallHeight)) })
        {
            var response = await _owner.GetAsync(url);
            Assert.Equal("image/jpeg", response.Content.Headers.ContentType!.MediaType);
            // The browser keeps it. A server in between may not, because not everyone may see it.
            Assert.Equal((true, TimeSpan.FromDays(365)), (response.Headers.CacheControl!.Private, response.Headers.CacheControl.MaxAge));
            var picture = await response.Content.ReadAsByteArrayAsync();
            Assert.Equal((expected.Item1, expected.Item2, SKEncodedImageFormat.Jpeg), TestPictures.Read(picture));
            Assert.DoesNotContain(TestPictures.Location, Encoding.Latin1.GetString(picture));
        }
    }

    public static TheoryData<string> BadFiles => ["empty", "text", "png", "too wide", "too high", "cut off"];

    [Theory]
    [MemberData(nameof(BadFiles))]
    public async Task Other_Files_Should_Be_Refused (string file)
    {
        var response = await TryUpload(_owner, file switch
        {
            "empty" => [],
            "text" => "<script>alert(1)</script>"u8.ToArray(),
            "png" => TestPictures.New(format: SKEncodedImageFormat.Png),
            "too wide" => TestPictures.New(width: 1601),
            "too high" => TestPictures.New(height: 1601),
            _ => TestPictures.New()[..100]
        });

        Assert.Equal("This picture can't be used. Choose another one.", (await Read<ProblemDetails>(response, HttpStatusCode.BadRequest)).Detail);
    }

    [Fact]
    public async Task Upload_Without_A_Picture_Should_Be_Refused ()
    {
        await Read<ProblemDetails>(await _owner.PostAsJsonAsync("/api/pictures", new { }), HttpStatusCode.BadRequest);
        await Read<ProblemDetails>(await _owner.PostAsJsonAsync("/api/pictures", new { data = (string?)null }), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Picture_Should_Be_Seen_By_Everyone_Who_Can_Open_The_Dish ()
    {
        var picture = await Upload(_owner);
        // Until it is in a dish, it is only for the user who uploaded it. Not even for administrators.
        Assert.Equal(HttpStatusCode.OK, await Open(_owner, picture));
        Assert.Equal(HttpStatusCode.NotFound, await Open(_admin, picture));
        Assert.Equal(HttpStatusCode.Unauthorized, await Open(api.CreateClient(), picture));
        Assert.Equal(HttpStatusCode.NotFound, await Open(_owner, Guid.NewGuid()));

        var dish = await SetPictures(_owner, await AddDish(_owner), picture);
        Assert.Equal([picture], dish.PictureIds);
        Assert.Equal(
            (HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.NotFound),
            (await Open(_owner, picture), await Open(_admin, picture), await Open(_reviewer, picture), await Open(_editor, picture)));

        await _owner.PostAsync($"/api/dishes/{dish.Id}/approval-request", null);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NotFound), (await Open(_reviewer, picture), await Open(_editor, picture)));
        await _owner.DeleteAsync($"/api/dishes/{dish.Id}/approval-request");
        Assert.Equal(HttpStatusCode.NotFound, await Open(_reviewer, picture));

        await Publish(dish);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (await Open(_reviewer, picture), await Open(_editor, picture)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Open(api.CreateClient(), picture));
    }

    [Fact]
    public async Task Picture_Should_Be_Seen_By_Everyone_Who_Eats_The_Dish ()
    {
        var mealType = await Read<MealOfTheDayTypeDto>(
            await _admin.PostAsJsonAsync("/api/meal-of-the-day-types", new { name = $"Meal {Guid.NewGuid():N}"[..30] }), HttpStatusCode.Created);
        var dish = await Read<DishDto>(await _owner.PostAsJsonAsync("/api/dishes", await api.NewDish(mealTypeId: mealType.Id)), HttpStatusCode.Created);
        var picture = await Upload(_owner);
        await SetPictures(_owner, dish, picture);
        Assert.Equal(HttpStatusCode.NotFound, await Open(_editor, picture));

        var menu = await Read<Contracts.MenuFeature.MenuGetDto>(await _owner.PostAsJsonAsync("/api/menus", new
        {
            startDate = "2026-01-01", endDate = "2026-01-01", mealOfTheDayTypes = new[] { mealType.Id },
            people = new[] { new { userId = await ApiFixture.GetUserId(_editor) } }
        }), HttpStatusCode.Created);
        await Read<Contracts.MenuFeature.MenuGetDto>(await _owner.PostAsync($"/api/menus/{menu.Id}/calendar", null));

        Assert.Equal(HttpStatusCode.OK, await Open(_editor, picture));
        Assert.Equal(HttpStatusCode.NotFound, await Open(_reviewer, picture));
    }

    [Fact]
    public async Task Only_A_New_Picture_Should_Need_Another_Approval ()
    {
        var (first, second) = (await Upload(_owner), await Upload(_owner));
        var dish = await SetPictures(_owner, await AddDish(_owner), first, second);
        await Publish(dish);

        Assert.False((await SetPictures(_owner, dish, second, first)).IsPrivate);
        dish = await SetPictures(_owner, dish, second);
        Assert.Equal((false, second), (dish.IsPrivate, dish.PictureIds.Single()));
        Assert.Equal(HttpStatusCode.NotFound, await Open(_owner, first));
        // Like the page of someone who still has the version without pictures open.
        dish = await SetPictures(_owner, dish, null);
        Assert.Equal((false, second), (dish.IsPrivate, dish.PictureIds.Single()));

        // We trust editors with public dishes.
        dish = await SetPictures(_editor, dish, second, await Upload(_editor));
        Assert.Equal((false, 2), (dish.IsPrivate, dish.PictureIds.Count));

        dish = await SetPictures(_owner, dish, [.. dish.PictureIds, await Upload(_owner)]);
        Assert.Equal((true, "Draft", 3), (dish.IsPrivate, dish.DishState, dish.PictureIds.Count));
    }

    [Fact]
    public async Task Dish_Should_Only_Get_New_Pictures_Of_The_User ()
    {
        var inUse = await Upload(_owner);
        await SetPictures(_owner, await AddDish(_owner), inUse);
        var dish = await AddDish(_owner);

        foreach (var picture in new[] { inUse, await Upload(_editor), Guid.NewGuid() })
            Assert.StartsWith(
                "One of the pictures is no longer there.",
                (await Read<ProblemDetails>(await TrySetPictures(_owner, dish, picture), HttpStatusCode.BadRequest)).Detail);

        var six = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Upload(_owner)));
        var error = await Read<ProblemDetails>(await TrySetPictures(_owner, dish, six), HttpStatusCode.BadRequest);
        Assert.Equal("A dish can have up to 5 pictures.", error.Detail);
        Assert.Equal(six[..5], (await SetPictures(_owner, dish, [.. six[..5], six[0]])).PictureIds);
    }
}
