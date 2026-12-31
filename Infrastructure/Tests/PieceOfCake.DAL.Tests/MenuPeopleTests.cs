using CSharpFunctionalExtensions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;

namespace PieceOfCake.DAL.Tests;

public class MenuPeopleTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime Date = new(2026, 1, 1);

    private MenuService Service (TestUser user) => new(Resources, NewUnitOfWork(), user);

    private async Task<Result<MenuGetDto>> AddMenu (params MenuPersonCreateDto[] people)
    {
        using var unitOfWork = NewUnitOfWork();
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);
        using var service = Service(CurrentUser);
        return await service.CreateAsync(new MenuCreateDto
        {
            StartDate = Date, EndDate = Date, People = people, MealOfTheDayTypes = [mealTypes.First().Id]
        }, None);
    }

    private async Task Remove (Guid menuId, ushort place)
    {
        using var service = Service(CurrentUser);
        Assert.True((await service.RemovePersonAsync(menuId, place, None)).IsSuccess);
    }

    private async Task Add (Guid menuId, MenuPersonAddDto person)
    {
        using var service = Service(CurrentUser);
        Assert.True((await service.AddPersonAsync(menuId, person, None)).IsSuccess);
    }

    private async Task<IEnumerable<(int, string)>> GetPeople (Guid menuId)
    {
        using var service = Service(CurrentUser);
        return (await service.GetByIdAsync(menuId, None)).Value.People.Select(x => ((int)x.Place, x.Name));
    }

    [Fact]
    public async Task People_Should_Be_Added_Moved_And_Removed ()
    {
        var anna = await AddUser("anna@example.com");
        var menu = (await AddMenu(new(CurrentUser.Id), new(Name: "Maria"), new(anna.Id), new(Name: "Иван"))).Value;
        Assert.Equal(4, menu.NumberOfPeople);
        Assert.Equal([(1, "owner@example.com"), (2, "Maria"), (3, "anna@example.com"), (4, "Иван")], await GetPeople(menu.Id));

        await Remove(menu.Id, 1);
        await Remove(menu.Id, 2);
        Assert.Equal([(3, "anna@example.com"), (4, "Иван")], await GetPeople(menu.Id));

        // Places 3 and 4 disappear, so both move to a free one.
        using (var service = Service(CurrentUser))
            Assert.True((await service.UpdateAsync(new MenuUpdateDto
            {
                Id = menu.Id, StartDate = Date, EndDate = Date, NumberOfPeople = 2, MealOfTheDayTypes = menu.MealOfTheDayTypes.Select(x => x.Id)
            }, None)).IsSuccess);
        Assert.Equal([(1, "anna@example.com"), (2, "Иван")], await GetPeople(menu.Id));

        // Capitals in an email address don't matter.
        await Remove(menu.Id, 1);
        await Add(menu.Id, new("Anna@Example.com"));
        await Remove(menu.Id, 2);
        await Add(menu.Id, new(Name: "Maria"));
        Assert.Equal([(1, "anna@example.com"), (2, "Maria")], await GetPeople(menu.Id));
    }

    [Fact]
    public async Task Display_Name_Should_Replace_The_Email_Address ()
    {
        var anna = await AddUser("anna@example.com");
        var menu = (await AddMenu(new(CurrentUser.Id), new(anna.Id), new(Name: "Anna"))).Value;
        await using (var context = NewContext())
        {
            var user = await context.Users.SingleAsync(x => x.Id == anna.Id);
            Assert.True(user.SetDisplayName(" Anna ", Resources).IsSuccess);
            await context.SaveChangesAsync();
        }

        Assert.Equal([(1, "owner@example.com"), (2, "Anna"), (3, "Anna")], await GetPeople(menu.Id));
    }

    [Theory]
    [InlineData("NULL", "NULL")]
    [InlineData("OwnerId", "'Maria'")]
    public async Task Database_Should_Reject_A_Person_Without_Exactly_A_User_Or_A_Name (string userId, string name)
    {
        await AddMenu(new MenuPersonCreateDto(Name: "Anna"));

        await using var context = NewContext();
        var error = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO MenuPerson (MenuId, Place, UserId, Name) SELECT Id, 2, {userId}, {name} FROM Menus"));

        Assert.Contains("CK_MenuPerson_UserOrName", error.Message);
    }

    [Fact]
    public async Task Menu_Should_Only_Be_For_Registered_Users ()
    {
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();

        var result = await AddMenu(new(CurrentUser.Id), new(first), new(Name: "Maria"), new(second));

        Assert.Equal($"There are no registered users with these ids: {first}, {second}.", result.Error);
        await using var context = NewContext();
        Assert.Empty(await context.Menus.ToListAsync());
    }

    [Fact]
    public async Task Linked_People_Should_List_The_Menu ()
    {
        var anna = await AddUser("anna@example.com");
        var linked = (await AddMenu(new(CurrentUser.Id), new(anna.Id))).Value;
        await AddMenu(new MenuPersonCreateDto(CurrentUser.Id));

        using (var service = Service(anna))
        {
            var menu = Assert.Single(await service.GetAllAsync(None));
            Assert.Equal(linked.Id, menu.Id);
            Assert.Equal(
                [new MenuPersonGetDto(1, CurrentUser.Id, "owner@example.com"), new MenuPersonGetDto(2, anna.Id, "anna@example.com")],
                menu.People);
        }

        // Owners get a menu once, also when they have a place in it.
        using (var service = Service(CurrentUser))
            Assert.Equal(2, (await service.GetAllAsync(None)).Count);
    }

    [Fact]
    public async Task Meals_Should_Be_Found_By_Person_And_Date ()
    {
        var anna = await AddUser("anna@example.com");
        var menu = (await AddMenu(new(CurrentUser.Id), new(anna.Id))).Value;
        await AddMenu(new MenuPersonCreateDto(anna.Id));

        MenuGetDto generated;
        using (var service = Service(CurrentUser))
            generated = (await service.GenerateDishesListAsync(menu.Id, None)).Value;
        var planned = generated.CalendarItems.Single().MealOfTheDayTypeDtos.Single();

        using var annasService = Service(anna);
        var date = DateOnly.FromDateTime(Date);
        // The other menu has no calendar yet.
        var found = Assert.Single(await annasService.GetMyMealsAsync(date, None));
        Assert.Equal(
            new MenuTitleDto { Id = menu.Id, Owner = new(CurrentUser.Id, "owner@example.com"), StartDate = date, EndDate = date, Name = null }, found.Menu);
        var meal = Assert.Single(found.Meals);
        Assert.Equal((planned.Name, planned.Dishes.ElementAt(1)), (meal.MealOfTheDayType.Name, meal.Dish));
        Assert.Empty(await annasService.GetMyMealsAsync(date.AddDays(-1), None));
        Assert.Empty(await annasService.GetMyMealsAsync(date.AddDays(1), None));
    }

    [Fact]
    public async Task Account_Should_Only_Be_Deleted_After_Emptying_Its_Places ()
    {
        var anna = await AddUser("anna@example.com");
        var menu = (await AddMenu(new(CurrentUser.Id), new(anna.Id))).Value;

        await using var context = NewContext();
        Task DeleteAccount (TestUser user) => context.Users.Where(x => x.Id == user.Id).ExecuteDeleteAsync();

        await Assert.ThrowsAsync<SqlException>(() => DeleteAccount(anna));
        await Remove(menu.Id, 2);
        await DeleteAccount(anna);

        // The places in someone's own menus go together with those menus.
        await DeleteAccount(CurrentUser);
        Assert.Empty(await context.Menus.ToListAsync());
    }
}
