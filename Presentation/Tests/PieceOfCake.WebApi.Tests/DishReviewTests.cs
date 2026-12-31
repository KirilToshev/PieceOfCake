using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Asking to make a dish public, and approving or rejecting it.
/// </summary>
[Collection(ApiCollection.Name)]
public class DishReviewTests(ApiFixture api) : IAsyncLifetime
{
    private readonly string _ownerEmail = $"{Guid.NewGuid():N}@example.com";
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _someoneElse = api.CreateSignedInClient(ApiFixture.NoClaims);
    private readonly HttpClient _reviewer = api.CreateSignedInClient(Claims.CanReview);
    private readonly HttpClient _editor = api.CreateSignedInClient(Claims.CanEdit);
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    public Task InitializeAsync () => SignIn(_owner, _ownerEmail, ApiFixture.NoClaims);

    public Task DisposeAsync () => Task.CompletedTask;

    private async Task SignIn (HttpClient client, string email, string access) => client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", (await api.RegisterAndLogin(email, access)).AccessToken);

    private static async Task<T> Read<T> (HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<string> ReadError (HttpResponseMessage response, HttpStatusCode expected) =>
        (await Read<ProblemDetails>(response, expected)).Detail!;

    private static Task<HttpResponseMessage> Get (HttpClient client, Guid id) => client.GetAsync($"/api/dishes/{id}");

    private static async Task<DishReviewDto?> GetReview (HttpClient client, Guid id) => (await Read<DishDto>(await Get(client, id))).Review;

    private static Task<HttpResponseMessage> Ask (HttpClient client, Guid id) => client.PostAsync($"/api/dishes/{id}/approval-request", null);

    private static Task<HttpResponseMessage> Withdraw (HttpClient client, Guid id) => client.DeleteAsync($"/api/dishes/{id}/approval-request");

    private static Task<HttpResponseMessage> Approve (HttpClient client, Guid id, DateTimeOffset? requestedAt) =>
        client.PostAsJsonAsync($"/api/dishes/{id}/approve", new { requestedAt });

    private static Task<HttpResponseMessage> Reject (HttpClient client, Guid id, DateTimeOffset? requestedAt = null, string? reason = "Too salty.") =>
        client.PostAsJsonAsync($"/api/dishes/{id}/reject", new { reason, requestedAt });

    /// <summary>
    /// Saves the dish as it is, with another description.
    /// </summary>
    private static async Task<DishDto> Change (HttpClient client, DishDto dish) => await Read<DishDto>(await client.PutAsJsonAsync(
        $"/api/dishes/{dish.Id}",
        new
        {
            dish.Id, dish.Name, description = $"Changed {Guid.NewGuid()}", dish.ServingSize,
            mealOfTheDayTypeIds = dish.MealOfTheDayTypes.Select(x => x.Id),
            ingredientsDtos = dish.Ingredients.Select(x => new { x.Quantity, measureUnitId = x.MeasureUnit.Id, productId = x.Product.Id })
        }));

    /// <summary>
    /// A dish with one new product.
    /// </summary>
    private async Task<DishDto> AddDish (HttpClient client)
    {
        var dish = await Read<DishDto>(
            await client.PostAsJsonAsync("/api/dishes", await api.NewDish($"Soup {Guid.NewGuid():N}")), HttpStatusCode.Created);
        var ingredient = Assert.Single(dish.Ingredients);
        return await Read<DishDto>(await client.PutAsJsonAsync($"/api/dishes/{dish.Id}", new
        {
            dish.Id, dish.Name, dish.Description, dish.ServingSize,
            mealOfTheDayTypeIds = dish.MealOfTheDayTypes.Select(x => x.Id),
            ingredientsDtos = new object[]
            {
                new { ingredient.Quantity, measureUnitId = ingredient.MeasureUnit.Id, productId = ingredient.Product.Id },
                new { quantity = 2, measureUnitId = ingredient.MeasureUnit.Id, productName = $"Product {Guid.NewGuid():N}"[..30] }
            }
        }));
    }

    private async Task<(DishDto Dish, DateTimeOffset RequestedAt)> AddWaitingDish (HttpClient client)
    {
        var dish = await Read<DishDto>(await Ask(client, (await AddDish(client)).Id));
        return (dish, dish.Review!.RequestedAt!.Value);
    }

    private async Task<DishDto> AddPublicDish (HttpClient client)
    {
        var (dish, requestedAt) = await AddWaitingDish(client);
        Assert.Equal(HttpStatusCode.NoContent, (await Approve(_reviewer, dish.Id, requestedAt)).StatusCode);
        return await Read<DishDto>(await Get(client, dish.Id));
    }

    private static async Task<DishDto?> FindWaiting (HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<DishDto[]>("/api/dishes/awaiting-approval"))!.SingleOrDefault(x => x.Id == id);

    [Fact]
    public async Task Approved_Dish_Should_Be_Public_With_Its_Products ()
    {
        var dish = await AddDish(_owner);
        Assert.Equal((true, null), (dish.Review!.CanAsk, dish.Review.RequestedAt));
        Assert.Null(await FindWaiting(_reviewer, dish.Id));

        var asked = (await Read<DishDto>(await Ask(_owner, dish.Id))).Review!;
        Assert.Equal((false, true, true, false), (asked.CanAsk, asked.CanWithdraw, asked.EndsWithChange, asked.CanApprove));
        Assert.Equal((null, 0), (asked.Owner, asked.NewProductIds.Count));

        foreach (var client in new[] { _reviewer, _admin })
        {
            var review = (await FindWaiting(client, dish.Id))!.Review!;
            Assert.Equal(new UserNameDto(await ApiFixture.GetUserId(_owner), _ownerEmail), review.Owner);
            Assert.Equal((asked.RequestedAt, true, true), (review.RequestedAt, review.CanApprove, review.CanReject));
            Assert.Equal([dish.Ingredients.Last().Product.Id], review.NewProductIds);
            Assert.Equal(review.RequestedAt, (await GetReview(client, dish.Id))!.RequestedAt);
        }
        foreach (var client in new[] { _someoneElse, _editor })
        {
            await ReadError(await Get(client, dish.Id), HttpStatusCode.NotFound);
            Assert.Equal(HttpStatusCode.Forbidden, (await Approve(client, dish.Id, asked.RequestedAt)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await Approve(_reviewer, dish.Id, asked.RequestedAt)).StatusCode);

        Assert.Null(await FindWaiting(_reviewer, dish.Id));
        var seenByOthers = await Read<DishDto>(await Get(_someoneElse, dish.Id));
        Assert.Equal((false, null), (seenByOthers.IsPrivate, seenByOthers.Review));
        foreach (var product in dish.Ingredients.Select(x => x.Product))
            Assert.False((await Read<ProductGetDto>(await _someoneElse.GetAsync($"/api/products/{product.Id}"))).IsPrivate);

        // The owner doesn't learn who it was.
        var seenByOwner = (await GetReview(_owner, dish.Id))!;
        Assert.NotNull(seenByOwner.ReviewedAt);
        Assert.Equal((null, null, false, true), (seenByOwner.Reviewer, seenByOwner.RequestedAt, seenByOwner.CanReject, seenByOwner.EndsWithChange));
        Assert.Equal($"test-{Claims.CanReview}@example.com", (await GetReview(_admin, dish.Id))!.Reviewer!.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rejected_Dish_Should_Be_Private_Until_Its_Owner_Changes_It (bool wasPublic)
    {
        DateTimeOffset? requestedAt = null;
        DishDto dish;
        if (wasPublic)
            dish = await AddPublicDish(_owner);
        else
            (dish, requestedAt) = await AddWaitingDish(_owner);

        Assert.StartsWith("Write why you reject this dish", await ReadError(await Reject(_reviewer, dish.Id, requestedAt, " "), HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.NoContent, (await Reject(_reviewer, dish.Id, requestedAt)).StatusCode);

        foreach (var client in new[] { _reviewer, _someoneElse })
            await ReadError(await Get(client, dish.Id), HttpStatusCode.NotFound);
        var review = (await GetReview(_owner, dish.Id))!;
        Assert.Equal(("Too salty.", null, false, false), (review.RejectionReason, review.Reviewer, review.CanAsk, review.CanWithdraw));
        Assert.Equal($"test-{Claims.CanReview}@example.com", (await GetReview(_admin, dish.Id))!.Reviewer!.Name);
        await ReadError(await Ask(_owner, dish.Id), HttpStatusCode.BadRequest);

        review = (await Change(_owner, dish)).Review!;
        Assert.Equal((null, null, true), (review.RejectionReason, review.ReviewedAt, review.CanAsk));
        Assert.NotNull((await Read<DishDto>(await Ask(_owner, dish.Id))).Review!.RequestedAt);
    }

    [Fact]
    public async Task Reviewer_Should_Not_Decide_About_A_Recipe_They_Did_Not_Read ()
    {
        var (dish, oldRequest) = await AddWaitingDish(_owner);
        await Change(_owner, dish);
        // It is a draft now, which reviewers can't see.
        await ReadError(await Approve(_reviewer, dish.Id, oldRequest), HttpStatusCode.NotFound);
        var newRequest = (await Read<DishDto>(await Ask(_owner, dish.Id))).Review!.RequestedAt;

        foreach (var outdated in new[]
        {
            await Approve(_reviewer, dish.Id, oldRequest), await Approve(_reviewer, dish.Id, null), await Reject(_reviewer, dish.Id, oldRequest)
        })
            Assert.StartsWith("This dish was changed or reviewed in the meantime.", await ReadError(outdated, HttpStatusCode.BadRequest));

        Assert.Equal(HttpStatusCode.NoContent, (await Approve(_reviewer, dish.Id, newRequest)).StatusCode);
        // Another reviewer still has the page open.
        await ReadError(await Reject(_admin, dish.Id, newRequest), HttpStatusCode.BadRequest);
        Assert.False((await Read<DishDto>(await Get(_owner, dish.Id))).IsPrivate);
    }

    [Fact]
    public async Task Only_A_Change_By_The_Owner_Should_Need_A_New_Review ()
    {
        var dish = await AddPublicDish(_owner);
        foreach (var client in new[] { _editor, _admin })
            Assert.False((await Change(client, dish)).IsPrivate);
        Assert.NotNull((await GetReview(_owner, dish.Id))!.ReviewedAt);

        var changed = await Change(_owner, dish);
        Assert.Equal((true, null, true), (changed.IsPrivate, changed.Review!.ReviewedAt, changed.Review.CanAsk));
        await ReadError(await Get(_someoneElse, dish.Id), HttpStatusCode.NotFound);

        // An administrator can fix something while the dish waits.
        var requestedAt = (await Read<DishDto>(await Ask(_owner, dish.Id))).Review!.RequestedAt;
        await Change(_admin, dish);
        Assert.Equal(requestedAt, (await GetReview(_owner, dish.Id))!.RequestedAt);

        // We trust editors with their own public dishes too, but not with new ones.
        var ownerWithClaim = api.CreateClient();
        await SignIn(ownerWithClaim, $"{Guid.NewGuid():N}@example.com", Claims.CanEdit);
        var (waiting, _) = await AddWaitingDish(ownerWithClaim);
        Assert.Null((await Change(ownerWithClaim, waiting)).Review!.RequestedAt);
        var ofEditor = await AddPublicDish(ownerWithClaim);
        Assert.False(ofEditor.Review!.EndsWithChange);
        Assert.False((await Change(ownerWithClaim, ofEditor)).IsPrivate);
    }

    [Fact]
    public async Task Only_The_Owner_And_Administrators_Should_Ask_And_Take_It_Back ()
    {
        var dish = await AddDish(_owner);
        foreach (var client in new[] { _someoneElse, _editor, _reviewer })
            await ReadError(await Ask(client, dish.Id), HttpStatusCode.NotFound);

        foreach (var client in new[] { _owner, _admin })
        {
            await Read<DishDto>(await Ask(client, dish.Id));
            await ReadError(await Withdraw(_someoneElse, dish.Id), HttpStatusCode.NotFound);
            Assert.StartsWith("Only the owner of a dish", await ReadError(await Withdraw(_reviewer, dish.Id), HttpStatusCode.Forbidden));
            Assert.True((await Read<DishDto>(await Withdraw(client, dish.Id))).Review!.CanAsk);
            Assert.Null(await FindWaiting(_reviewer, dish.Id));
            await ReadError(await Withdraw(client, dish.Id), HttpStatusCode.BadRequest);
        }

        Assert.StartsWith("Only the owner of a dish", await ReadError(await Ask(_someoneElse, await api.FindStartingDish()), HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task Public_Dish_Without_Owner_Should_Not_Be_Rejected ()
    {
        var id = await api.FindStartingDish();

        Assert.False((await GetReview(_reviewer, id))!.CanReject);
        Assert.StartsWith("This dish has no owner who could improve it", await ReadError(await Reject(_reviewer, id), HttpStatusCode.BadRequest));
        await ReadError(await Reject(_reviewer, Guid.NewGuid()), HttpStatusCode.NotFound);
    }
}
