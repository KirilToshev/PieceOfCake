using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Services;

namespace PieceOfCake.DAL.Tests;

public class MenuPeopleTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private const string Owner = "owner@example.com";
    private const string Anna = "anna@example.com";
    private const string Boris = "boris@example.com";

    private static readonly CancellationToken None = CancellationToken.None;

    private MenuService Service (TestUser user) => new(Resources, NewUnitOfWork(), user);

    private async Task<Guid> AddMenu ()
    {
        using var unitOfWork = NewUnitOfWork();
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);
        using var service = Service(CurrentUser);
        return (await service.CreateAsync(new MenuCreateDto
        {
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 1),
            NumberOfPeople = 3,
            MealOfTheDayTypes = [mealTypes.First().Id]
        }, None)).Value.Id;
    }

    private async Task Link (Guid menuId, params string[] emails)
    {
        using var service = Service(CurrentUser);
        var result = await service.LinkPeopleAsync(menuId, new(emails), None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error : null);
    }

    private async Task Unlink (Guid menuId, params string[] emails)
    {
        using var service = Service(CurrentUser);
        Assert.True((await service.UnlinkPeopleAsync(menuId, new(emails), None)).IsSuccess);
    }

    private async Task<IEnumerable<(ushort, string)>> GetPeople (Guid menuId)
    {
        using var service = Service(CurrentUser);
        return (await service.GetByIdAsync(menuId, None)).Value.People.Select(x => (x.Place, x.Email));
    }

    [Fact]
    public async Task People_Should_Be_Linked_Moved_And_Removed ()
    {
        await AddUser(Anna);
        await AddUser(Boris);
        var menu = await AddMenu();
        Assert.Equal([(1, Owner)], await GetPeople(menu));

        // Capitals in an email address don't matter.
        await Link(menu, "Anna@Example.com", "anna@example.com", Boris);
        Assert.Equal([(1, Owner), (2, Anna), (3, Boris)], await GetPeople(menu));

        await Unlink(menu, Owner, "ANNA@example.com");
        Assert.Equal([(3, Boris)], await GetPeople(menu));

        // Place 3 disappears, so Boris moves to a free one.
        using (var service = Service(CurrentUser))
        {
            var current = (await service.GetByIdAsync(menu, None)).Value;
            Assert.True((await service.UpdateAsync(new MenuUpdateDto
            {
                Id = menu,
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 1, 1),
                NumberOfPeople = 2,
                MealOfTheDayTypes = current.MealOfTheDayTypes.Select(x => x.Id)
            }, None)).IsSuccess);
        }
        Assert.Equal([(1, Boris)], await GetPeople(menu));

        await Link(menu, Owner);
        Assert.Equal([(1, Boris), (2, Owner)], await GetPeople(menu));
    }

    [Fact]
    public async Task Linked_People_Should_List_The_Menu ()
    {
        var anna = await AddUser(Anna);
        var linked = await AddMenu();
        await AddMenu();
        await Link(linked, Anna);

        using (var service = Service(anna))
        {
            var menu = Assert.Single(await service.GetAllAsync(None));
            Assert.Equal(linked, menu.Id);
            Assert.Equal([new MenuPersonGetDto(1, Owner), new MenuPersonGetDto(2, Anna)], menu.People);
        }

        // Owners get a menu once, also when they have a place in it.
        using (var service = Service(CurrentUser))
            Assert.Equal(2, (await service.GetAllAsync(None)).Count);
    }

    [Fact]
    public async Task Account_Should_Only_Be_Deleted_After_Emptying_Its_Places ()
    {
        var anna = await AddUser(Anna);
        var menu = await AddMenu();
        await Link(menu, Anna);

        await using var context = NewContext();
        Task DeleteAccount (TestUser user) => context.Users.Where(x => x.Id == user.Id).ExecuteDeleteAsync();

        await Assert.ThrowsAsync<SqlException>(() => DeleteAccount(anna));
        await Unlink(menu, Anna);
        await DeleteAccount(anna);

        // The places in someone's own menus go together with those menus.
        await DeleteAccount(CurrentUser);
        Assert.Empty(await context.Menus.ToListAsync());
    }
}
