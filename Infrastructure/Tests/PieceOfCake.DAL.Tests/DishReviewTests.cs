using Microsoft.EntityFrameworkCore;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.DAL.Tests;

public class DishReviewTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    private DishService NewService (TestUser user) => new(Resources, NewUnitOfWork(), user);

    private async Task<DishUpdateDto> NewDish (string name, Guid id = default)
    {
        using var unitOfWork = NewUnitOfWork();
        return new DishUpdateDto
        {
            Id = id, Name = name, Description = "Description", ServingSize = 2,
            MealOfTheDayTypeIds = [(await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None)).First().Id],
            IngredientsDtos =
            [
                new IngredientCreateDto
                {
                    Quantity = 1, ProductName = "Tahini", MeasureUnitId = (await unitOfWork.MeasureUnitRepository.GetAsync(None)).First().Id
                }
            ]
        };
    }

    private async Task<Guid> AddWaitingDish (string name)
    {
        using var service = NewService(CurrentUser);
        var id = (await service.CreateAsync(await NewDish(name), None)).Value.Id;
        Assert.True((await service.AskForApprovalAsync(id, None)).IsSuccess);
        return id;
    }

    [Fact]
    public async Task Waiting_Dishes_Should_Be_Listed_With_The_Oldest_Request_First ()
    {
        var reviewer = await AddUser("reviewer@example.com") with { CanReview = true };
        var (first, second, third) = (await AddWaitingDish("Beans"), await AddWaitingDish("Apple pie"), await AddWaitingDish("Cake"));
        using (var service = NewService(CurrentUser))
        {
            await service.WithdrawFromApprovalAsync(first, None);
            // Goes to the end of the queue.
            await service.AskForApprovalAsync(first, None);
        }

        using var reviews = NewService(reviewer);
        var waiting = await reviews.GetAwaitingApprovalAsync(None);

        Assert.Equal([second, third, first], waiting.Select(x => x.Id));
        Assert.All(waiting, x => Assert.Equal("owner@example.com", x.Review!.Owner!.Name));

        // The time comes back from the database exactly as the reviewer read it.
        Assert.True((await reviews.ApproveAsync(second, new(waiting.First().Review!.RequestedAt), None)).IsSuccess);
        Assert.Equal([third, first], (await reviews.GetAwaitingApprovalAsync(None)).Select(x => x.Id));
    }

    /// <summary>
    /// Both read the dish before one of them saves it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    // Then the dish waits again, like when the reviewer read it.
    [InlineData(true)]
    public async Task Change_And_Approval_At_The_Same_Time_Should_Not_Publish_The_New_Recipe (bool asksAgain)
    {
        var reviewer = await AddUser("reviewer@example.com");
        var id = await AddWaitingDish("Soup");
        using var unitOfWork = NewUnitOfWork();
        var readByReviewer = (await unitOfWork.DishRepository.GetByIdAsync(id, None))!;

        using (var service = NewService(CurrentUser))
        {
            Assert.True((await service.UpdateAsync(await NewDish("New recipe", id), None)).IsSuccess);
            if (asksAgain)
                Assert.True((await service.AskForApprovalAsync(id, None)).IsSuccess);
        }
        Assert.True((await readByReviewer.ApproveAsync(reviewer.Id, DateTimeOffset.UtcNow, Resources, unitOfWork, None)).IsSuccess);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => unitOfWork.SaveAsync(None));

        await using var context = NewContext();
        var saved = await context.Dishes.SingleAsync(x => x.Id == id);
        Assert.Equal(
            ("New recipe", asksAgain ? DishState.AwaitingApproval : DishState.Draft, Visibility.Private, asksAgain, null),
            (saved.Name.Value, saved.DishState.State, saved.Visibility, saved.Review.IsWaiting, saved.Review.ReviewerId));
        // The products weren't published either.
        Assert.Equal(Visibility.Private, (await context.Products.SingleAsync(x => x.Name == "Tahini")).Visibility);
    }

    [Fact]
    public async Task Migration_Should_Make_Changed_Public_Dishes_Active_Again ()
    {
        var id = await AddWaitingDish("Soup");
        await using var context = NewContext();
        await context.Database.MigrateAsync("20261231075310_AddProductOwnerAndVisibility");
        // Like after a change by an editor, before this migration.
        await context.Database.ExecuteSqlAsync($"UPDATE Dishes SET DishState = 1");
        await context.Database.MigrateAsync();

        var dishes = await context.Dishes.ToListAsync();
        Assert.Equal((DishState.Draft, Visibility.Private), dishes.Where(x => x.Id == id).Select(x => (x.DishState.State, x.Visibility)).Single());
        Assert.All(dishes.Where(x => x.Id != id), x => Assert.Equal((DishState.Active, Visibility.Public), (x.DishState.State, x.Visibility)));
        Assert.Equal(7, dishes.Count);
    }
}
