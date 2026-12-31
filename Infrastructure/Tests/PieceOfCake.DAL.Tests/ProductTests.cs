using Microsoft.EntityFrameworkCore;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Core.Common.Enumerations;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Private and public products. The names are from no starting product.
/// </summary>
public class ProductTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    private async Task<Guid> AddProduct (TestUser user, string name)
    {
        using var service = new ProductService(Resources, NewUnitOfWork(), user);
        return (await service.CreateAsync(new ProductCreateDto { Name = name }, None)).Value.Id;
    }

    /// <summary>
    /// Adds a dish, or changes the ingredients of one. The quantities are 1, 2 and so on.
    /// </summary>
    private async Task<DishDto> SaveDish (TestUser user, Guid? id, params string[] products)
    {
        using var unitOfWork = NewUnitOfWork();
        var unit = (await unitOfWork.MeasureUnitRepository.GetAsync(None)).First().Id;
        var dish = new DishUpdateDto
        {
            Id = id ?? Guid.Empty, Name = "Dish", Description = "Description", ServingSize = 2,
            MealOfTheDayTypeIds = [(await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None)).First().Id],
            IngredientsDtos = [.. products.Select((x, index) => new IngredientCreateDto { Quantity = index + 1, MeasureUnitId = unit, ProductName = x })]
        };
        using var service = new DishService(Resources, NewUnitOfWork(), user);
        var result = id is null ? await service.CreateAsync(dish, None) : await service.UpdateAsync(dish, None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error : null);
        return result.Value;
    }

    /// <summary>
    /// Reads the products with this name back: the owner and who can see them.
    /// </summary>
    private async Task<IEnumerable<(Guid? OwnerId, Visibility Visibility)>> ReadProducts (string name)
    {
        await using var context = NewContext();
        return (await context.Products.Where(x => x.Name == name).ToListAsync()).Select(x => (x.OwnerId, x.Visibility));
    }

    private async Task<IEnumerable<(string Name, float Quantity)>> ReadIngredients (Guid dishId)
    {
        using var unitOfWork = NewUnitOfWork();
        return (await unitOfWork.DishRepository.GetByIdAsync(dishId, None))!.Ingredients.Select(x => (x.Product.Name.Value, x.Quantity));
    }

    [Fact]
    public async Task Public_Product_Should_Replace_The_Private_Ones_Of_Everyone ()
    {
        var anna = await AddUser("anna@example.com");
        var editor = await AddUser("editor@example.com") with { CanEdit = true };
        var ofAnna = await SaveDish(anna, null, "Salt", "Tahini", "Sumac");
        var ofOwner = await SaveDish(CurrentUser, null, "tahini", "salt");
        Assert.Equal(new Guid?[] { anna.Id, CurrentUser.Id }.Order(), (await ReadProducts("Tahini")).Select(x => x.OwnerId).Order());

        await AddProduct(editor, "TAHINI");

        Assert.Equal([(editor.Id, Visibility.Public)], await ReadProducts("Tahini"));
        // Every ingredient keeps its place and quantity.
        Assert.Equal([("Salt", 1f), ("TAHINI", 2f), ("Sumac", 3f)], await ReadIngredients(ofAnna.Id));
        Assert.Equal([("TAHINI", 1f), ("Salt", 2f)], await ReadIngredients(ofOwner.Id));

        // The same with a new name.
        using (var service = new ProductService(Resources, NewUnitOfWork(), editor))
        {
            var paste = await AddProduct(editor, "Sumac powder");
            Assert.True((await service.UpdateAsync(new() { Id = paste, Name = "sumac" }, None)).IsSuccess);
        }
        Assert.Equal([(editor.Id, Visibility.Public)], await ReadProducts("Sumac"));
        Assert.Equal([("Salt", 1f), ("TAHINI", 2f), ("sumac", 3f)], await ReadIngredients(ofAnna.Id));
    }

    [Fact]
    public async Task Approved_Dish_Should_Make_Its_Products_Public ()
    {
        var anna = await AddUser("anna@example.com");
        var ofAnna = await SaveDish(anna, null, "Tahini");
        var dish = await SaveDish(CurrentUser, null, "Tahini", "Salt", "Sumac");

        using (var unitOfWork = NewUnitOfWork())
        {
            var entity = (await unitOfWork.DishRepository.GetByIdAsync(dish.Id, None))!;
            Assert.True(entity.SubmitForApproval(DateTimeOffset.UtcNow).IsSuccess);
            Assert.True((await entity.ApproveAsync(anna.Id, DateTimeOffset.UtcNow, Resources, unitOfWork, None)).IsSuccess);
            await unitOfWork.SaveAsync(None);
        }

        Assert.Equal([(CurrentUser.Id, Visibility.Public)], await ReadProducts("Tahini"));
        Assert.Equal([(CurrentUser.Id, Visibility.Public)], await ReadProducts("Sumac"));
        Assert.Equal([("Tahini", 1f)], await ReadIngredients(ofAnna.Id));
        Assert.Equal([("Tahini", 1f), ("Salt", 2f), ("Sumac", 3f)], await ReadIngredients(dish.Id));
    }

    [Fact]
    public async Task New_Product_In_A_Public_Dish_Should_Be_Public_At_Once ()
    {
        var editor = await AddUser("editor@example.com") with { CanEdit = true };
        var ofOwner = await SaveDish(CurrentUser, null, "Tahini");
        // Also a new product of an editor is private, as long as the dish is.
        await SaveDish(editor, null, "Sumac");
        Assert.Equal([(editor.Id, Visibility.Private)], await ReadProducts("Sumac"));
        Guid startingDish;
        await using (var context = NewContext())
            startingDish = (await context.Dishes.SingleAsync(x => x.Name == "Lentil soup")).Id;

        await SaveDish(editor, startingDish, "Lentils", "Tahini", "Sumac");

        // The dish has no owner, and its new products get the same.
        Assert.Equal([(null, Visibility.Public)], await ReadProducts("Tahini"));
        Assert.Equal([(null, Visibility.Public)], await ReadProducts("Sumac"));
        Assert.Equal([("Lentils", 1f), ("Tahini", 2f), ("Sumac", 3f)], await ReadIngredients(startingDish));
        Assert.Equal([("Tahini", 1f)], await ReadIngredients(ofOwner.Id));
    }

    [Fact]
    public async Task New_Product_Should_Belong_To_The_Owner_Of_The_Dish ()
    {
        var admin = await AddUser("admin@example.com") with { IsAdmin = true, CanEdit = true };
        var dish = await SaveDish(CurrentUser, null, "Tahini");

        await SaveDish(admin, dish.Id, "Tahini", "Sumac");

        Assert.Equal([(CurrentUser.Id, Visibility.Private)], await ReadProducts("Sumac"));
    }

    [Fact]
    public async Task Dish_Should_Refuse_Private_Products_Of_Others ()
    {
        var product = await AddProduct(CurrentUser, "Tahini");
        var editor = await AddUser("editor@example.com") with { CanEdit = true };
        using var unitOfWork = NewUnitOfWork();
        var ingredient = new IngredientCreateDto
        {
            Quantity = 1, MeasureUnitId = (await unitOfWork.MeasureUnitRepository.GetAsync(None)).First().Id, ProductId = product
        };
        async Task<string?> Save (TestUser user, IngredientCreateDto ingredient)
        {
            using var service = new DishService(Resources, NewUnitOfWork(), user);
            var result = await service.CreateAsync(new DishCreateDto
            {
                Name = "Dish", Description = "Description", ServingSize = 2, IngredientsDtos = [ingredient],
                MealOfTheDayTypeIds = [(await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None)).First().Id]
            }, None);
            return result.IsFailure ? result.Error : null;
        }

        Assert.Null(await Save(CurrentUser, ingredient));
        // An editor can see it on the page with all products, but not use it.
        Assert.Equal($"Element with Id={product} does not exist.", await Save(editor, ingredient));
        foreach (var unclear in new[] { ingredient with { ProductId = null }, ingredient with { ProductName = "Sumac" } })
            Assert.Equal("Each ingredient needs either a product or the name of a new one.", await Save(CurrentUser, unclear));
        Assert.Empty(await ReadProducts("Sumac"));
    }

    [Fact]
    public async Task Private_Products_Of_Deleted_Accounts_Can_Have_The_Same_Name ()
    {
        foreach (var email in new[] { "anna@example.com", "boris@example.com" })
            await AddProduct(await AddUser(email), "Tahini");

        await using (var context = NewContext())
            await context.Users.ExecuteDeleteAsync();

        Assert.Equal([(null, Visibility.Private), (null, Visibility.Private)], await ReadProducts("Tahini"));
    }

    [Fact]
    public async Task Migration_Should_Make_Existing_Products_Public ()
    {
        await AddProduct(CurrentUser, "Tahini");
        await using (var context = NewContext())
        {
            await context.Database.MigrateAsync("20261230213918_AddMenuInvitations");
            await context.Database.MigrateAsync();
        }

        Assert.Equal([(null, Visibility.Public)], await ReadProducts("Tahini"));
        Assert.Equal([(null, Visibility.Public)], await ReadProducts("Lentils"));
    }
}
