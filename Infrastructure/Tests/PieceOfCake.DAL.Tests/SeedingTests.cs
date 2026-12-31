using Microsoft.EntityFrameworkCore;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.DAL.Tests;

public class SeedingTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    [Fact]
    public async Task New_Database_Should_Have_Starting_Data ()
    {
        using var unitOfWork = NewUnitOfWork();
        var units = await unitOfWork.MeasureUnitRepository.GetAsync(None);
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);
        var dishes = await unitOfWork.DishRepository.GetAsync(None);

        Assert.Contains("kg", units.Select(x => x.Name.Value));
        Assert.Equal([("Breakfast", 1), ("Lunch", 2), ("Dinner", 3)], mealTypes.Select(x => (x.Name.Value, x.Position)).OrderBy(x => x.Position));
        Assert.Equal(6, dishes.Count);
        Assert.All(dishes, dish => Assert.Equal((DishState.Active, Visibility.Public), (dish.DishState.State, dish.Visibility)));
        var oatmeal = dishes.Single(x => x.Name.Value == "Oatmeal with banana");
        Assert.Equal(["Bananas", "Honey", "Milk", "Rolled oats"], oatmeal.Ingredients.Select(x => x.Product.Name.Value).Order());
        Assert.Equal("Breakfast", Assert.Single(oatmeal.MealOfTheDayTypes).Name.Value);
    }

    [Fact]
    public async Task Menu_Should_Be_Generated_From_Starting_Data ()
    {
        using var unitOfWork = NewUnitOfWork();
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);

        using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
        var menu = await service.CreateAsync(new MenuCreateDto
        {
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 7),
            People = [new(CurrentUser.Id), new(Name: "Maria")],
            MealOfTheDayTypes = mealTypes.Select(x => x.Id).ToArray()
        }, None);
        var generated = await service.GenerateDishesListAsync(menu.Value.Id, None);

        Assert.True(generated.IsSuccess);
        Assert.Equal(7, generated.Value.CalendarItems.Count());
        Assert.All(generated.Value.CalendarItems.SelectMany(x => x.MealOfTheDayTypeDtos), meal => Assert.Equal(2, meal.Dishes.Count()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Migrating_Again_Should_Not_Bring_Back_Deleted_Dishes (bool async)
    {
        await DeleteDishes();

        await MigrateAgain(async);

        using var unitOfWork = NewUnitOfWork();
        Assert.Empty(await unitOfWork.DishRepository.GetAsync(None));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Migrating_Should_Seed_Database_Without_Data (bool async)
    {
        await DeleteDishes();
        using (var context = NewContext())
        {
            await context.Products.ExecuteDeleteAsync();
            await context.MeasureUnits.ExecuteDeleteAsync();
            await context.MealOfTheDayTypes.ExecuteDeleteAsync();
        }

        await MigrateAgain(async);

        using var unitOfWork = NewUnitOfWork();
        Assert.Equal(6, (await unitOfWork.DishRepository.GetAsync(None)).Count);
    }

    private async Task DeleteDishes ()
    {
        using var context = NewContext();
        context.Dishes.RemoveRange(await context.Dishes.ToListAsync());
        await context.SaveChangesAsync();
    }

    // The application uses MigrateAsync, the EF Core tools and bundles use Migrate. Each calls its own seeding delegate.
    private async Task MigrateAgain (bool async)
    {
        using var context = NewContext();
        if (async)
            await context.Database.MigrateAsync();
        else
            context.Database.Migrate();
    }
}
