using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Dishes;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the pages about approving dishes, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppReviewTests(ApiFixture api) : IAsyncLifetime
{
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());
    private readonly ServiceProvider _reviewerApp = WebAppTests.NewWebApp(api.CreateClient());
    private readonly string _product = $"Product {Guid.NewGuid():N}"[..20];
    private Guid _dishId;

    public async Task InitializeAsync()
    {
        await api.RegisterAndLogin(_email);
        Assert.Null(await WebAppTests.SignIn(_app, _email, "Correct-horse-1"));
        Assert.Null(await WebAppTests.SignIn(_reviewerApp, $"test-{Claims.CanReview}@example.com", "Correct-horse-1"));

        var form = await OpenForm();
        (form.Name, form.Description, form.Servings) = ("Test soup", "Boil.", 3);
        form.MealTypes[0].IsChosen = true;
        form.AddIngredientCommand.Execute(null);
        foreach (var (row, product) in form.Ingredients.Zip(["Salt", _product]))
            (row.ProductName, row.Quantity, row.MeasureUnitId) = (product, 1, form.MeasureUnits[0].Id);
        await form.Ingredients[1].FindProductAsync();
        form.Ingredients[1].AddProduct();
        _dishId = await Save(form);
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _reviewerApp.DisposeAsync();
    }

    private async Task<DishFormViewModel> OpenForm(Guid? id = null)
    {
        var form = _app.GetRequiredService<DishFormViewModel>();
        await form.LoadCommand.ExecuteAsync(id);
        Assert.Null(form.Error);
        return form;
    }

    private static async Task<Guid> Save(DishFormViewModel form)
    {
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Null(form.SaveError);
        return form.SavedId!.Value;
    }

    private static async Task<DishViewModel> OpenDish(IServiceProvider app, Guid id)
    {
        var page = app.GetRequiredService<DishViewModel>();
        await page.LoadCommand.ExecuteAsync(id);
        return page;
    }

    private async Task<DishToReview?> FindInReviews()
    {
        var list = _reviewerApp.GetRequiredService<ReviewListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        Assert.Equal(list.Dishes.Count == 0 ? "No dish waits for approval." : null, list.Hint);
        return list.Dishes.SingleOrDefault(x => x.Id == _dishId);
    }

    private async Task Ask()
    {
        var page = await OpenDish(_app, _dishId);
        await page.Review!.AskCommand.ExecuteAsync(null);
        // The page has a new review now.
        Assert.StartsWith("Waits for approval since ", page.Review.Status);
    }

    [Fact]
    public async Task Owner_Should_Ask_For_Approval_And_Take_It_Back()
    {
        var page = await OpenDish(_app, _dishId);
        Assert.Equal((null, true, false, false), (page.Review!.Status, page.Review.CanAsk, page.Review.CanWithdraw, page.Review.CanReject));
        Assert.StartsWith("This dish is private. You can ask to share it", page.Review.Help);
        Assert.Null((await OpenForm(_dishId)).ReviewNotice);

        await page.Review.AskCommand.ExecuteAsync(null);
        Assert.Equal((false, true, null, null), (page.Review.CanAsk, page.Review.CanWithdraw, page.Review.Owner, page.Review.Help));
        Assert.StartsWith("This dish waits for approval. When you change the recipe or add a picture", (await OpenForm(_dishId)).ReviewNotice);
        var waiting = await FindInReviews();
        Assert.Equal(("Test soup", $"Owner: {_email}", page.Review.Status), (waiting?.Name, waiting?.Owner, waiting?.Status));

        await page.Review.WithdrawCommand.ExecuteAsync(null);
        Assert.Equal((null, true), (page.Review.Status, page.Review.CanAsk));
        Assert.Null(await FindInReviews());
    }

    [Fact]
    public async Task Reviewer_Should_Approve_A_Dish_And_Take_That_Back()
    {
        await Ask();
        var page = await OpenDish(_reviewerApp, _dishId);
        Assert.Equal([_product], page.Dish!.Ingredients.Where(x => page.Review!.IsNewProduct(x.Product.Id)).Select(x => x.Product.Name));
        Assert.Equal((true, "Reject", $"Owner: {_email}"), (page.Review!.CanApprove, page.Review.RejectLabel, page.Review.Owner));
        await page.Review.ApproveCommand.ExecuteAsync(null);
        Assert.Equal((true, null), (page.Review.IsReviewed, page.Review.Error));

        var ofOwner = await OpenDish(_app, _dishId);
        Assert.False(ofOwner.Dish!.IsPrivate);
        Assert.Matches(@"^Approved on \d+ \w+ \d{4}\.$", ofOwner.Review!.Status);
        Assert.StartsWith("This dish is public. When you change the recipe or add a picture", (await OpenForm(_dishId)).ReviewNotice);

        // Someone else decided already.
        var outdated = await OpenDish(_reviewerApp, _dishId);
        await page.Review.ApproveCommand.ExecuteAsync(null);
        Assert.Equal(false, page.Review.IsReviewed);
        Assert.StartsWith("This dish was changed or reviewed in the meantime.", page.Review.Error);

        Assert.EndsWith($" by test-{Claims.CanReview}@example.com.", outdated.Review!.Status);
        Assert.Equal((false, true, "Take back the approval"), (outdated.Review.CanApprove, outdated.Review.CanReject, outdated.Review.RejectLabel));
        outdated.Review.NewRejectionReason = "Not a soup.";
        await outdated.Review.RejectCommand.ExecuteAsync(null);
        Assert.True(outdated.Review.IsReviewed);
        Assert.True((await OpenDish(_app, _dishId)).Dish!.IsPrivate);
    }

    [Fact]
    public async Task Owner_Should_Read_Why_The_Dish_Was_Rejected()
    {
        await Ask();
        var review = (await OpenDish(_reviewerApp, _dishId)).Review!;
        review.StartRejectingCommand.Execute(null);
        await review.RejectCommand.ExecuteAsync(null);
        Assert.Equal((true, false), (review.IsRejecting, review.IsReviewed));
        Assert.StartsWith("Write why you reject this dish", review.Error);
        review.CancelRejectingCommand.Execute(null);
        Assert.Equal((false, null), (review.IsRejecting, review.Error));
        review.NewRejectionReason = " Too much salt. ";
        await review.RejectCommand.ExecuteAsync(null);
        Assert.True(review.IsReviewed);
        Assert.Null((await OpenDish(_reviewerApp, _dishId)).Dish);

        var page = await OpenDish(_app, _dishId);
        Assert.Matches(@"^Rejected on \d+ \w+ \d{4}\.$", page.Review!.Status);
        Assert.Equal(("Too much salt.", false), (page.Review.RejectionReason, page.Review.CanAsk));
        Assert.StartsWith("Change the dish first.", page.Review.Help);

        var form = await OpenForm(_dishId);
        Assert.Equal("This dish was rejected: Too much salt.", form.ReviewNotice);
        await Save(form);
        await Ask();
    }

    [Fact]
    public async Task Review_Should_Only_Be_Shown_To_People_Who_Need_It()
    {
        var id = await api.FindStartingDish();
        foreach (var app in new[] { _app, _reviewerApp })
        {
            var page = await OpenDish(app, id);
            Assert.NotNull(page.Dish);
            Assert.Null(page.Review);
        }

        var refused = await _app.GetRequiredService<ApiClient>().GetAsync<DishDto[]>("api/dishes/awaiting-approval");
        Assert.True(refused.IsFailure);
    }
}
