using Microsoft.EntityFrameworkCore;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Enumerations;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Runs the real services against SQL Server, to test the mappings, repositories and specifications together.
/// </summary>
public class PersistenceTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    private async Task<Guid> AddProduct (string name)
    {
        using var service = new ProductService(Resources, NewUnitOfWork(), CurrentUser);
        return (await service.CreateAsync(new ProductCreateDto { Name = name }, None)).Value.Id;
    }

    private async Task<Guid> AddMeasureUnit (string name)
    {
        using var service = new MeasureUnitService(Resources, NewUnitOfWork());
        return (await service.CreateAsync(new MeasureUnitCreateDto { Name = name }, None)).Value.Id;
    }

    private async Task<Guid> AddMealType (string name)
    {
        using var service = new MealOfTheDayTypeService(Resources, NewUnitOfWork());
        return (await service.CreateAsync(new MealOfTheDayTypeCreateDto { Name = name }, None)).Value.Id;
    }

    private async Task<Guid> AddDish (string name, Guid productId, Guid measureUnitId, params Guid[] mealTypeIds)
    {
        using var service = new DishService(Resources, NewUnitOfWork(), CurrentUser);
        return (await service.CreateAsync(new DishCreateDto
        {
            Name = name,
            Description = "Description",
            ServingSize = 2,
            MealOfTheDayTypeIds = mealTypeIds,
            IngredientsDtos = [new IngredientCreateDto { Quantity = 1.5f, ProductId = productId, MeasureUnitId = measureUnitId }]
        }, None)).Value.Id;
    }

    private async Task<Guid> AddMenu (params Guid[] mealTypeIds)
    {
        using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
        return (await service.CreateAsync(new MenuCreateDto
        {
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 2),
            People = [new(CurrentUser.Id), new(Name: "Maria")],
            MealOfTheDayTypes = mealTypeIds
        }, None)).Value.Id;
    }

    [Theory]
    [InlineData(Visibility.Private)]
    [InlineData(Visibility.Public)]
    public async Task Database_Should_Reject_Duplicate_Name_Saved_By_A_Concurrent_Request (Visibility visibility)
    {
        using var first = NewUnitOfWork();
        using var second = NewUnitOfWork();
        var carrot = await Product.CreateAsync(CurrentUser.Id, "Carrot", visibility, Resources, first, None);
        var duplicate = await Product.CreateAsync(CurrentUser.Id, "carrot", visibility, Resources, second, None);
        first.ProductRepository.Insert(carrot.Value);
        second.ProductRepository.Insert(duplicate.Value);

        await first.SaveAsync(None);

        await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveAsync(None));
    }

    [Fact]
    public async Task Create_Should_Reject_Existing_Name ()
    {
        await AddProduct("Carrot");

        using var service = new ProductService(Resources, NewUnitOfWork(), CurrentUser);
        var result = await service.CreateAsync(new ProductCreateDto { Name = "Carrot" }, None);

        Assert.True(result.IsFailure);
    }

    [Theory]
    [InlineData("Carrot")]
    [InlineData("carrot")]
    public async Task Update_Should_Allow_Own_Name_In_Any_Case (string name)
    {
        var product = await AddProduct("Carrot");
        var unit = await AddMeasureUnit("Carrot");
        var mealType = await AddMealType("Carrot");

        using (var products = new ProductService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await products.UpdateAsync(new() { Id = product, Name = name }, None)).IsSuccess);
        using (var units = new MeasureUnitService(Resources, NewUnitOfWork()))
            Assert.True((await units.UpdateAsync(new() { Id = unit, Name = name }, None)).IsSuccess);
        using (var mealTypes = new MealOfTheDayTypeService(Resources, NewUnitOfWork()))
            Assert.True((await mealTypes.UpdateAsync(new() { Id = mealType, Name = name }, None)).IsSuccess);

        using var unitOfWork = NewUnitOfWork();
        Assert.Equal(name, (await unitOfWork.ProductRepository.GetByIdAsync(product, None))!.Name.Value);
        Assert.Equal(name, (await unitOfWork.MeasureUnitRepository.GetByIdAsync(unit, None))!.Name.Value);
        Assert.Equal(name, (await unitOfWork.MealOfTheDayTypeRepository.GetByIdAsync(mealType, None))!.Name.Value);
    }

    [Fact]
    public async Task Update_Should_Reject_Name_Of_Another_Entity_In_Any_Case ()
    {
        await AddProduct("Carrot");
        var pepper = await AddProduct("Pepper");

        using var service = new ProductService(Resources, NewUnitOfWork(), CurrentUser);
        var result = await service.UpdateAsync(new() { Id = pepper, Name = "carrot" }, None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Dish_Should_Be_Read_Back_With_Related_Data ()
    {
        var product = await AddProduct("Carrot");
        var unit = await AddMeasureUnit("bunch");
        var lunch = await AddMealType("Brunch");
        var dinner = await AddMealType("Supper");
        var id = await AddDish("Soup", product, unit, lunch, dinner);

        using var service = new DishService(Resources, NewUnitOfWork(), CurrentUser);
        var dish = (await service.GetByIdAsync(id, None)).Value;

        Assert.Equal("Soup", dish.Name);
        Assert.Equal(2, dish.ServingSize);
        Assert.Equal("Draft", dish.DishState);
        Assert.Equal(["Brunch", "Supper"], dish.MealOfTheDayTypes.Select(x => x.Name).Order());
        var ingredient = Assert.Single(dish.Ingredients);
        Assert.Equal(1.5f, ingredient.Quantity);
        Assert.Equal("Carrot", ingredient.Product.Name);
        Assert.Equal("bunch", ingredient.MeasureUnit.Name);
    }

    [Fact]
    public async Task Dish_Update_Should_Replace_Ingredients_And_Meal_Types ()
    {
        var carrot = await AddProduct("Carrot");
        var pepper = await AddProduct("Pepper");
        var unit = await AddMeasureUnit("bunch");
        var lunch = await AddMealType("Brunch");
        var dinner = await AddMealType("Supper");
        var id = await AddDish("Soup", carrot, unit, lunch);

        using (var service = new DishService(Resources, NewUnitOfWork(), CurrentUser))
        {
            var result = await service.UpdateAsync(new DishUpdateDto
            {
                Id = id,
                Name = "Stew",
                Description = "Changed",
                ServingSize = 4,
                MealOfTheDayTypeIds = [lunch, dinner],
                IngredientsDtos =
                [
                    new IngredientCreateDto { Quantity = 3, ProductId = carrot, MeasureUnitId = unit },
                    new IngredientCreateDto { Quantity = 4, ProductId = pepper, MeasureUnitId = unit }
                ]
            }, None);
            Assert.True(result.IsSuccess);
        }

        using var readService = new DishService(Resources, NewUnitOfWork(), CurrentUser);
        var dish = (await readService.GetByIdAsync(id, None)).Value;
        Assert.Equal("Stew", dish.Name);
        Assert.Equal(["Brunch", "Supper"], dish.MealOfTheDayTypes.Select(x => x.Name).Order());
        Assert.Equal([3f, 4f], dish.Ingredients.Select(x => x.Quantity).Order());
    }

    [Fact]
    public async Task Combined_Specifications_Should_Be_Translated_To_Sql ()
    {
        var carrot = await AddProduct("Carrot");
        var pepper = await AddProduct("Pepper");
        var unit = await AddMeasureUnit("bunch");
        var lunch = await AddMealType("Brunch");
        var dinner = await AddMealType("Supper");
        var soup = await AddDish("Soup", carrot, unit, lunch);
        await AddDish("Stew", pepper, unit, lunch);
        await AddDish("Salad", carrot, unit, dinner);
        var withCarrot = new DishWithProductSpecification(carrot);
        var forLunch = new DishForMealOfTheDayTypesSpecification([lunch]);

        using var unitOfWork = NewUnitOfWork();
        var both = await unitOfWork.DishRepository.GetAsync(withCarrot.And(forLunch), None);
        var either = await unitOfWork.DishRepository.GetAsync(withCarrot.Or(forLunch), None);

        Assert.Equal(soup, Assert.Single(both).Id);
        Assert.Equal(3, either.Count);
    }

    [Fact]
    public async Task Dish_State_And_Visibility_Should_Be_Read_Back ()
    {
        var id = await AddDish("Soup", await AddProduct("Carrot"), await AddMeasureUnit("bunch"), await AddMealType("Brunch"));

        using (var unitOfWork = NewUnitOfWork())
        {
            var dish = await unitOfWork.DishRepository.GetByIdAsync(id, None);
            Assert.Equal(Visibility.Private, dish!.Visibility);
            Assert.True(dish.SubmitForApproval(DateTimeOffset.UtcNow).IsSuccess);
            Assert.True((await dish.ApproveAsync(CurrentUser.Id, DateTimeOffset.UtcNow, Resources, unitOfWork, None)).IsSuccess);
            unitOfWork.DishRepository.Update(dish);
            await unitOfWork.SaveAsync(None);
        }

        using var readUnitOfWork = NewUnitOfWork();
        var saved = await readUnitOfWork.DishRepository.GetByIdAsync(id, None);
        Assert.Equal(DishState.Active, saved!.DishState.State);
        Assert.Equal(Visibility.Public, saved.Visibility);
    }

    [Fact]
    public async Task Visibility_Migration_Should_Only_Make_Dishes_Without_Owner_Public ()
    {
        await AddDish("Soup", await AddProduct("Carrot"), await AddMeasureUnit("bunch"), await AddMealType("Brunch"));
        await using var context = NewContext();

        await context.Database.MigrateAsync("20261229134855_AddMealTypePosition");
        await context.Database.MigrateAsync();

        Assert.Equal(["Private"], await ReadVisibilities("IS NOT NULL"));
        Assert.Equal(Enumerable.Repeat("Public", 6), await ReadVisibilities("IS NULL"));

        // Reads the stored text itself.
        Task<List<string>> ReadVisibilities (string owner) =>
            context.Database.SqlQueryRaw<string>($"SELECT Visibility FROM Dishes WHERE OwnerId {owner}").ToListAsync();
    }

    [Fact]
    public async Task Menu_Calendar_Should_Be_Generated_Twice_And_Read_Back ()
    {
        var product = await AddProduct("Carrot");
        var unit = await AddMeasureUnit("bunch");
        var lunch = await AddMealType("Brunch");
        var dinner = await AddMealType("Supper");
        var soup = await AddDish("Soup", product, unit, lunch);
        await AddDish("Dinner only", product, unit, dinner);
        var id = await AddMenu(lunch);

        for (var i = 0; i < 2; i++)
        {
            using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
            var generated = await service.GenerateDishesListAsync(id, None);
            Assert.True(generated.IsSuccess);
        }

        using var readService = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
        var menu = (await readService.GetByIdAsync(id, None)).Value;
        Assert.Equal(new DateOnly(2026, 1, 1), menu.StartDate);
        Assert.Equal(new DateOnly(2026, 1, 2), menu.EndDate);
        Assert.Equal(2, menu.CalendarItems.Count());
        Assert.All(menu.CalendarItems, day =>
        {
            var meal = Assert.Single(day.MealOfTheDayTypeDtos);
            Assert.Equal("Brunch", meal.Name);
            Assert.Equal([soup, soup], meal.Dishes.Select(x => x.Id));
        });
        Assert.Single(await readService.GetAllAsync(None));
    }

    [Fact]
    public async Task Shuffled_Calendar_Should_Replace_The_Saved_One_And_Release_Its_Dishes ()
    {
        var (product, unit, lunch) = (await AddProduct("Carrot"), await AddMeasureUnit("bunch"), await AddMealType("Brunch"));
        // Two people and two servings, so each of the two days gets its own dish.
        Guid[] dishes = [await AddDish("Soup", product, unit, lunch), await AddDish("Salad", product, unit, lunch)];
        var id = await AddMenu(lunch);
        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.GenerateDishesListAsync(id, None)).IsSuccess);
        var secondDay = new DateOnly(2026, 1, 2);
        var saved = await ReadLunches();
        Assert.Equal(dishes.Order(), saved.Order());
        var pie = await AddDish("Pie", product, unit, lunch);

        CalendarItemDto[] proposal;
        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            proposal = (await service.ShuffleCalendarAsync(id, new() { Today = secondDay }, None)).Value;
        Assert.Equal([saved[0], pie], Lunches(proposal));
        Assert.Equal(saved, await ReadLunches());

        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.UpdateCalendarAsync(id, new()
            {
                Today = secondDay,
                Days = proposal.Select(day => new CalendarDayDto(day.Date, [new(lunch, [pie, pie])])).ToArray()
            }, None)).IsSuccess);

        // The first day is over, so it keeps its dish.
        Assert.Equal([saved[0], pie], await ReadLunches());
        Assert.Equal("Dish can't be deleted, because it is used in 1 menu.", (await DeleteDish(pie)).Error);
        Assert.True((await DeleteDish(saved[1])).IsSuccess);

        async Task<Guid[]> ReadLunches ()
        {
            using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
            return Lunches((await service.GetByIdAsync(id, None)).Value.CalendarItems);
        }

        static Guid[] Lunches (IEnumerable<CalendarItemDto> calendar) =>
            calendar.Select(day => Assert.Single(Assert.Single(day.MealOfTheDayTypeDtos).Dishes.Select(x => x.Id).Distinct())).ToArray();
    }

    [Fact]
    public async Task Delete_Should_Be_Refused_Only_While_In_Use ()
    {
        var product = await AddProduct("Carrot");
        var unit = await AddMeasureUnit("bunch");
        var lunch = await AddMealType("Brunch");
        var dish = await AddDish("Soup", product, unit, lunch);
        var otherDish = await AddDish("Salad", product, unit, lunch);
        // Two people and two servings, so each of the two days gets its own dish.
        var menu = await AddMenu(lunch);

        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.GenerateDishesListAsync(menu, None)).IsSuccess);

        Assert.Equal("Dish can't be deleted, because it is used in 1 menu.", (await DeleteDish(dish)).Error);
        Assert.Equal("Dish can't be deleted, because it is used in 1 menu.", (await DeleteDish(otherDish)).Error);
        Assert.Equal("Meal type can't be deleted, because it is used in 2 dishes and 1 menu.", (await DeleteMealType(lunch)).Error);
        Assert.Equal("Product can't be deleted, because it is used in 2 dishes.", (await DeleteProduct(product)).Error);
        Assert.Equal("Measure Unit can't be deleted, because it is used in 2 dishes.", (await DeleteMeasureUnit(unit)).Error);

        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.DeleteAsync(menu, None)).IsSuccess);

        Assert.True((await DeleteDish(dish)).IsSuccess);
        Assert.True((await DeleteDish(otherDish)).IsSuccess);
        Assert.True((await DeleteMealType(lunch)).IsSuccess);
        Assert.True((await DeleteProduct(product)).IsSuccess);
        Assert.True((await DeleteMeasureUnit(unit)).IsSuccess);
    }

    [Fact]
    public async Task Menu_Should_Keep_Its_Calendar_When_Its_Name_Changes ()
    {
        var lunch = await AddMealType("Brunch");
        var dish = await AddDish("Soup", await AddProduct("Carrot"), await AddMeasureUnit("bunch"), lunch);
        var id = await AddMenu(lunch);
        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.GenerateDishesListAsync(id, None)).IsSuccess);

        foreach (var name in new[] { "Почивка", null })
        {
            using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
            var updated = (await service.UpdateAsync(new MenuUpdateDto
            {
                Id = id, Name = name, StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 1, 2),
                NumberOfPeople = 2, MealOfTheDayTypes = [lunch]
            }, None)).Value;
            using var readService = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
            var saved = (await readService.GetByIdAsync(id, None)).Value;

            foreach (var menu in new[] { updated, saved })
            {
                Assert.Equal(name, menu.Name);
                Assert.Equal(2, menu.CalendarItems.Count());
                Assert.All(menu.CalendarItems, day => Assert.Equal([dish, dish], Assert.Single(day.MealOfTheDayTypeDtos).Dishes.Select(x => x.Id)));
            }
        }
    }

    [Fact]
    public async Task Menu_Update_Should_Release_Its_Dishes ()
    {
        var lunch = await AddMealType("Brunch");
        var dish = await AddDish("Soup", await AddProduct("Carrot"), await AddMeasureUnit("bunch"), lunch);
        var menu = await AddMenu(lunch);

        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.GenerateDishesListAsync(menu, None)).IsSuccess);

        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.UpdateAsync(new MenuUpdateDto
            {
                Id = menu,
                StartDate = new DateTime(2026, 2, 1),
                EndDate = new DateTime(2026, 2, 1),
                NumberOfPeople = 2,
                MealOfTheDayTypes = [lunch]
            }, None)).IsSuccess);

        Assert.True((await DeleteDish(dish)).IsSuccess);
    }

    private async Task<CSharpFunctionalExtensions.Result> DeleteDish (Guid id)
    {
        using var service = new DishService(Resources, NewUnitOfWork(), CurrentUser);
        return await service.DeleteAsync(id, None);
    }

    private async Task<CSharpFunctionalExtensions.Result> DeleteMealType (Guid id)
    {
        using var service = new MealOfTheDayTypeService(Resources, NewUnitOfWork());
        return await service.DeleteAsync(id, None);
    }

    private async Task<CSharpFunctionalExtensions.Result> DeleteProduct (Guid id)
    {
        using var service = new ProductService(Resources, NewUnitOfWork(), CurrentUser);
        return await service.DeleteAsync(id, None);
    }

    private async Task<CSharpFunctionalExtensions.Result> DeleteMeasureUnit (Guid id)
    {
        using var service = new MeasureUnitService(Resources, NewUnitOfWork());
        return await service.DeleteAsync(id, None);
    }

    [Theory]
    [InlineData("PEPPER", "Black pepper test", "Pepper test")]
    [InlineData("k pep", "Black pepper test")]
    [InlineData("%", "Milk 2% test")]
    [InlineData("_")]
    public async Task Product_Should_Be_Found_By_A_Part_Of_Its_Name (string text, params string[] expected)
    {
        foreach (var name in new[] { "Black pepper test", "Pepper test", "Milk 2% test" })
            await AddProduct(name);

        var products = await NewUnitOfWork().ProductRepository.GetAsync(new WithTextInNameSpecification<Product>(text), None);

        Assert.Equal(expected, products.Select(x => x.Name.Value).Where(x => x.EndsWith(" test")).Order());
    }

    [Fact]
    public async Task Meals_Should_Have_The_Same_Order_Everywhere ()
    {
        var (first, second, third) = (await AddMealType("C"), await AddMealType("B"), await AddMealType("A"));
        var dishId = await AddDish("Soup", await AddProduct("Leek"), await AddMeasureUnit("bunch"), third, first, second);
        var menuId = await AddMenu(second, third, first);
        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.GenerateDishesListAsync(menuId, None)).IsSuccess);
        await AssertOrder("C", "B", "A");

        // After breakfast, lunch and dinner of the starting data. The calendar was made before the move.
        using (var service = new MealOfTheDayTypeService(Resources, NewUnitOfWork()))
            Assert.Equal(["Breakfast", "Lunch", "Dinner", "A", "C", "B"], (await service.MoveAsync(third, 4, None)).Value.Select(x => x.Name));
        await AssertOrder("A", "C", "B");

        async Task AssertOrder (params string[] expected)
        {
            using var mealTypes = new MealOfTheDayTypeService(Resources, NewUnitOfWork());
            using var dishes = new DishService(Resources, NewUnitOfWork(), CurrentUser);
            using var menus = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
            var menu = (await menus.GetByIdAsync(menuId, None)).Value;

            Assert.Equal(expected, (await mealTypes.GetAllAsync(None)).Skip(3).Select(x => x.Name));
            Assert.Equal(expected, (await dishes.GetByIdAsync(dishId, None)).Value.MealOfTheDayTypes.Select(x => x.Name));
            Assert.Equal(expected, menu.MealOfTheDayTypes.Select(x => x.Name));
            Assert.All(menu.CalendarItems, day => Assert.Equal(expected, day.MealOfTheDayTypeDtos.Select(x => x.Name)));
            Assert.Equal(expected, Assert.Single(await menus.GetMyMealsAsync(new DateOnly(2026, 1, 1), None)).Meals.Select(x => x.MealOfTheDayType.Name));
        }
    }
}
