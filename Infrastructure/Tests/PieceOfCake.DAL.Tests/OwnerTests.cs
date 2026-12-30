using Microsoft.EntityFrameworkCore;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;

namespace PieceOfCake.DAL.Tests;

public class OwnerTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    private async Task AddMenu (TestUser user)
    {
        using var unitOfWork = NewUnitOfWork();
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);
        using var service = new MenuService(Resources, NewUnitOfWork(), user);
        Assert.True((await service.CreateAsync(new MenuCreateDto
        {
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 2),
            People = [new(user.Id)],
            MealOfTheDayTypes = [mealTypes.First().Id]
        }, None)).IsSuccess);
    }

    [Fact]
    public async Task Users_Should_Only_List_Their_Own_Menus ()
    {
        var other = await AddUser("other@example.com");
        await AddMenu(CurrentUser);
        await AddMenu(other);

        async Task<int> CountMenus (TestUser user)
        {
            using var service = new MenuService(Resources, NewUnitOfWork(), user);
            return (await service.GetAllAsync(None)).Count;
        }

        Assert.Equal(1, await CountMenus(CurrentUser));
        Assert.Equal(1, await CountMenus(other));
        Assert.Equal(1, await CountMenus(other with { CanEdit = true }));
        // They can open the menus of others, but then their own would get lost in this list.
        Assert.Equal(1, await CountMenus(other with { IsAdmin = true }));
    }

    [Fact]
    public async Task Deleting_An_Account_Should_Delete_Its_Menus_But_Keep_Its_Dishes ()
    {
        await AddMenu(CurrentUser);
        await using (var context = NewContext())
            await context.Dishes.Where(x => x.Name == "Lentil soup")
                .ExecuteUpdateAsync(x => x.SetProperty(dish => dish.OwnerId, CurrentUser.Id));

        await using (var context = NewContext())
            await context.Users.Where(x => x.Id == CurrentUser.Id).ExecuteDeleteAsync();

        await using var newContext = NewContext();
        Assert.Empty(await newContext.Menus.ToListAsync());
        Assert.Null((await newContext.Dishes.SingleAsync(x => x.Name == "Lentil soup")).OwnerId);
    }
}
