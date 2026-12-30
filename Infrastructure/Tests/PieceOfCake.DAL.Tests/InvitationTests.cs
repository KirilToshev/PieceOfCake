using Microsoft.EntityFrameworkCore;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.Specifications;
using PieceOfCake.Core.MenuFeature.ValueObjects;

namespace PieceOfCake.DAL.Tests;

public class InvitationTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    /// <summary>
    /// The owner has place 1, Maria place 2, and place 3 is free.
    /// </summary>
    private async Task<Guid> AddMenu ()
    {
        using var unitOfWork = NewUnitOfWork();
        var mealTypes = await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None);
        var menu = Menu.Create(
            CurrentUser.Id, new(2026, 1, 1), new(2026, 1, 1),
            [MenuPerson.ForUser(CurrentUser.Id), MenuPerson.Create(null, "Maria", Resources).Value],
            [mealTypes.First()], Resources, numberOfPeople: 3).Value;
        unitOfWork.MenuRepository.Insert(menu);
        await unitOfWork.SaveAsync(None);
        return menu.Id;
    }

    private async Task<string> Invite (Guid menuId, ushort place)
    {
        using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
        return (await service.InviteAsync(menuId, place, None)).Value.Code;
    }

    private async Task<bool> Accept (string code, TestUser user)
    {
        using var unitOfWork = NewUnitOfWork();
        return (await new InvitationService(Resources, unitOfWork, user).AcceptAsync(code, None)).IsSuccess;
    }

    private async Task<IEnumerable<(int, string)>> GetPeople (Guid menuId)
    {
        using var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser);
        return (await service.GetByIdAsync(menuId, None)).Value.People.Select(x => ((int)x.Place, x.Name));
    }

    [Fact]
    public async Task Invited_Users_Should_Take_The_Place_Of_A_Name_And_A_Free_One ()
    {
        TestUser anna = await AddUser("anna@example.com"), boris = await AddUser("boris@example.com");
        var menuId = await AddMenu();
        string old = await Invite(menuId, 2), forMaria = await Invite(menuId, 2), forFreePlace = await Invite(menuId, 3);

        Assert.False(await Accept(old, anna));
        Assert.True(await Accept(forMaria, anna));
        Assert.False(await Accept(forMaria, boris));
        Assert.True(await Accept(forFreePlace, boris));

        Assert.Equal([(1, "owner@example.com"), (2, "anna@example.com"), (3, "boris@example.com")], await GetPeople(menuId));
        await using var context = NewContext();
        Assert.Empty((await context.Menus.SingleAsync(x => x.Id == menuId)).Invitations);
    }

    /// <summary>
    /// Both find the invitation before one of them has saved. The database refuses the second one.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Two_People_At_The_Same_Time_Should_Not_Both_Get_The_Place (ushort place)
    {
        TestUser anna = await AddUser("anna@example.com"), boris = await AddUser("boris@example.com");
        var menuId = await AddMenu();
        var code = await Invite(menuId, place);

        async Task<IUnitOfWork> PrepareAccept (TestUser user)
        {
            var unitOfWork = NewUnitOfWork();
            var menu = (await unitOfWork.MenuRepository.FirstOrDefaultAsync(new MenuWithInvitationSpecification(code), None))!;
            Assert.True(menu.AcceptInvitation(code, user.Id, DateTimeOffset.UtcNow, Resources).IsSuccess);
            return unitOfWork;
        }

        using IUnitOfWork first = await PrepareAccept(anna), second = await PrepareAccept(boris);
        await first.SaveAsync(None);
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => second.SaveAsync(None));

        Assert.Contains((place, "anna@example.com"), await GetPeople(menuId));
        Assert.DoesNotContain("boris@example.com", (await GetPeople(menuId)).Select(x => x.Item2));
    }

    [Fact]
    public async Task Invitations_Should_Go_With_The_Menu ()
    {
        var menuId = await AddMenu();
        await Invite(menuId, 3);

        using (var service = new MenuService(Resources, NewUnitOfWork(), CurrentUser))
            Assert.True((await service.DeleteAsync(menuId, None)).IsSuccess);

        await using var context = NewContext();
        Assert.Equal(0, await context.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM MenuInvitation").SingleAsync());
    }
}
