using Microsoft.EntityFrameworkCore;
using PieceOfCake.Application.AccountFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.DAL.Tests;

public class AccountServiceTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    /// <summary>
    /// Adds a dish with a new product and a meal type of the same name, so a menu for that meal type only gets this dish.
    /// </summary>
    private async Task AddDish (TestUser owner, string name)
    {
        using var unitOfWork = NewUnitOfWork();
        using var mealTypes = new MealOfTheDayTypeService(Resources, NewUnitOfWork());
        using var dishes = new DishService(Resources, NewUnitOfWork(), owner);
        Assert.True((await dishes.CreateAsync(new DishCreateDto
        {
            Name = name, Description = "Description", ServingSize = 2,
            MealOfTheDayTypeIds = [(await mealTypes.CreateAsync(new MealOfTheDayTypeCreateDto { Name = name }, None)).Value.Id],
            IngredientsDtos =
            [
                new IngredientCreateDto
                {
                    Quantity = 1,
                    ProductName = name,
                    MeasureUnitId = (await unitOfWork.MeasureUnitRepository.GetAsync(None)).First().Id
                }
            ]
        }, None)).IsSuccess);
    }

    private async Task<Guid> AddMenu (TestUser owner, string dishName, params TestUser[] people)
    {
        using var unitOfWork = NewUnitOfWork();
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);
        using var service = new MenuService(Resources, NewUnitOfWork(), owner);
        var menu = (await service.CreateAsync(new MenuCreateDto
        {
            StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 1, 1),
            People = people.Select(x => new MenuPersonCreateDto(x.Id)).ToList(),
            MealOfTheDayTypes = [mealTypes.Single(x => x.Name == dishName).Id]
        }, None)).Value;
        Assert.True((await service.GenerateDishesListAsync(menu.Id, None)).IsSuccess);
        return menu.Id;
    }

    [Fact]
    public async Task Deleting_An_Account_Should_Only_Keep_What_Others_Use ()
    {
        var anna = await AddUser("anna@example.com");
        foreach (var name in new[] { "Unused", "In own menu", "In menu of others", "In menu without owner", "Public" })
            await AddDish(anna, name);
        await AddDish(CurrentUser, "Of someone else");
        // Like after a change by an editor: a draft again, but still public.
        await using (var context = NewContext())
        {
            await context.Dishes.Where(x => x.Name == "Public")
                .ExecuteUpdateAsync(x => x.SetProperty(dish => dish.Visibility, Visibility.Public));
            await context.Products.Where(x => x.Name == "Public")
                .ExecuteUpdateAsync(x => x.SetProperty(product => product.Visibility, Visibility.Public));
        }

        // One picture for each dish, and one that Anna never saved with a dish..
        using (var unitOfWork = NewUnitOfWork())
        {
            foreach (var dish in (await unitOfWork.DishRepository.GetAsync(None)).Where(x => x.Description == "Description"))
            {
                var picture = new DishPicture(anna.Id, [1], [2], DateTimeOffset.UtcNow);
                Assert.True(dish.Update(dish.Name, dish.Description, dish.ServingSize, dish.MealOfTheDayTypes, dish.Ingredients,
                    Resources, keepsReview: true, pictures: [picture]).IsSuccess);
            }
            unitOfWork.DishPictureRepository.Insert(new DishPicture(anna.Id, [1], [2], DateTimeOffset.UtcNow));
            await unitOfWork.SaveAsync(None);
        }

        // Anna wants to share one that stays, and reviewed one of someone else.
        using (var unitOfWork = NewUnitOfWork())
        {
            var dishesByName = (await unitOfWork.DishRepository.GetAsync(None)).ToDictionary(x => x.Name.Value);
            foreach (var name in new[] { "Unused", "In menu of others", "Of someone else" })
                Assert.True(dishesByName[name].SubmitForApproval(DateTimeOffset.UtcNow).IsSuccess);
            Assert.True(dishesByName["Of someone else"].Reject(anna.Id, "Too salty.", DateTimeOffset.UtcNow, Resources).IsSuccess);
            await unitOfWork.SaveAsync(None);
        }

        await AddMenu(anna, "In own menu", anna, CurrentUser);
        await AddMenu(anna, "Public", CurrentUser);
        // Older menus can contain private dishes of others. New ones can't, so these change their owner afterwards.
        var menuOfOthers = await AddMenu(anna, "In menu of others", CurrentUser, anna);
        var menuWithoutOwner = await AddMenu(anna, "In menu without owner", anna);
        await using (var context = NewContext())
            foreach (var (id, newOwner) in new (Guid, Guid?)[] { (menuOfOthers, CurrentUser.Id), (menuWithoutOwner, null) })
                await context.Menus.Where(x => x.Id == id).ExecuteUpdateAsync(x => x.SetProperty(menu => menu.OwnerId, newOwner));

        using (var unitOfWork = NewUnitOfWork())
            await new AccountService(Resources, unitOfWork, anna).DeleteMyAccountAsync(None);

        await using var newContext = NewContext();
        Assert.Equal([CurrentUser.Id], await newContext.Users.Select(x => x.Id).ToListAsync());

        var dishes = await newContext.Dishes.Where(x => x.Description == "Description").ToListAsync();
        (string, Guid?, Visibility)[] expected =
        [
            ("In menu of others", null, Visibility.Private), ("In menu without owner", null, Visibility.Private),
            ("Of someone else", CurrentUser.Id, Visibility.Private), ("Public", null, Visibility.Public)
        ];
        Assert.Equal(expected, dishes.Select(x => (x.Name.Value, x.OwnerId, x.Visibility)).OrderBy(x => x.Value));
        Assert.All(dishes, x => Assert.False(x.Review.IsWaiting));
        Assert.Equal(DishState.Draft, dishes.Single(x => x.Name == "In menu of others").DishState.State);
        // The rest of the review stays.
        var reviewed = dishes.Single(x => x.Name == "Of someone else");
        Assert.Equal((null, "Too salty."), (reviewed.Review.ReviewerId, reviewed.Review.RejectionReason));
        Assert.NotNull(reviewed.Review.ReviewedAt);
        Assert.All(dishes, x => Assert.Null(Assert.Single(x.Pictures).UploaderId));
        Assert.Equal(dishes.Count, await newContext.DishPictures.CountAsync());
        Assert.Equal(dishes.Count, await newContext.Set<DishPictureContent>().CountAsync());
        // The products of the dishes that stay, with the same names.
        var products = await newContext.Products.ToListAsync();
        var startingProducts = products.Where(x => x.OwnerId is null && x.Visibility == Visibility.Public && x.Name != "Public");
        Assert.Equal(expected, products.Except(startingProducts).Select(x => (x.Name.Value, x.OwnerId, x.Visibility)).OrderBy(x => x.Value));

        // The others keep their place, and the calendar stays.
        var menus = await newContext.Menus.ToDictionaryAsync(x => x.Id);
        Assert.Equal(new[] { menuOfOthers, menuWithoutOwner }.Order(), menus.Keys.Order());
        var person = Assert.Single(menus[menuOfOthers].People);
        Assert.Equal(1, person.Place);
        Assert.Equal(CurrentUser.Id, person.UserId);
        Assert.Empty(menus[menuWithoutOwner].People);
        Assert.Equal(2, Assert.Single(Assert.Single(menus[menuOfOthers].Calendar).MealOfTheDayTypes).Dishes.Count());
    }
}
