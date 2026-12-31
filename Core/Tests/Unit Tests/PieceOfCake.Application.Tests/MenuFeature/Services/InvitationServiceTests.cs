using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.MenuFeature.Services;

public class InvitationServiceTests : TestsBase
{
    private const string OwnerOnly = "Menu can only be changed or deleted by its owner or an administrator.";
    private const string NotFound = "This invitation doesn't work anymore.";

    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly TestUser Owner = new(Guid.NewGuid());
    private static readonly TestUser Anna = new(Guid.NewGuid());
    private static readonly TestUser Boris = new(Guid.NewGuid());

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly Menu _menu;

    /// <summary>
    /// The owner has place 1, Anna place 2, Maria place 3, and place 4 is free.
    /// </summary>
    public InvitationServiceTests ()
    {
        _menu = Menu.Create(
            Owner.Id, DateTime.Now, DateTime.Now,
            [MenuPerson.ForUser(Owner.Id), MenuPerson.ForUser(Anna.Id), MenuPerson.Create(null, "Maria", Resources).Value],
            [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources, "Holiday", 4).Value;

        _unitOfWork.MenuRepository.GetByIdAsync(_menu.Id, None).Returns(_menu);
        _unitOfWork.MenuRepository.FirstOrDefaultAsync(default!, default).ReturnsForAnyArgs(
            call => call.Arg<Specification<Menu>>().IsSatisfiedBy(_menu) ? _menu : null);
        _unitOfWork.UserRepository.GetNamesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, string>
        {
            [Owner.Id] = "Owner", [Anna.Id] = "Anna", [Boris.Id] = "Boris"
        });
    }

    private MenuService Menus (TestUser user) => new(Resources, _unitOfWork, user);

    private InvitationService Invitations (TestUser user) => new(Resources, _unitOfWork, user);

    [Fact]
    public async Task Invited_User_Should_See_The_Menu_And_Join_It ()
    {
        var created = (await Menus(Owner).InviteAsync(_menu.Id, 3, None)).Value;
        Assert.InRange(created.ExpiresAt, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7));
        var today = DateOnly.FromDateTime(DateTime.Now);

        Assert.Equal(
            new InvitationGetDto
            {
                Menu = new() { Id = _menu.Id, Owner = new(Owner.Id, "Owner"), StartDate = today, EndDate = today, Name = "Holiday" },
                PersonName = "Maria",
                IsInMenu = false
            },
            (await Invitations(Boris).GetAsync(created.Code, None)).Value);
        await _unitOfWork.Received(1).SaveAsync(None);

        Assert.True((await Invitations(Boris).AcceptAsync(created.Code, None)).IsSuccess);
        await _unitOfWork.Received(2).SaveAsync(None);
        Assert.Contains(new MenuPersonGetDto(3, Boris.Id, "Boris"), (await Menus(Boris).GetByIdAsync(_menu.Id, None)).Value.People);

        Assert.StartsWith(NotFound, (await Invitations(Boris).GetAsync(created.Code, None)).Error);
    }

    [Fact]
    public async Task Someone_In_The_Menu_Should_Not_Join_Again ()
    {
        var code = (await Menus(Owner).InviteAsync(_menu.Id, 4, None)).Value.Code;
        _unitOfWork.ClearReceivedCalls();

        var seen = (await Invitations(Anna).GetAsync(code, None)).Value;
        Assert.Equal((null, true), (seen.PersonName, seen.IsInMenu));
        Assert.StartsWith("You already have a place", (await Invitations(Anna).AcceptAsync(code, None)).Error);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task Wrong_Or_Expired_Code_Should_Not_Work ()
    {
        var expired = _menu.Invite(4, DateTimeOffset.UtcNow.AddDays(-8), Resources).Value;

        foreach (var code in new[] { "wrong", expired })
        {
            Assert.StartsWith(NotFound, (await Invitations(Boris).GetAsync(code, None)).Error);
            Assert.StartsWith(NotFound, (await Invitations(Boris).AcceptAsync(code, None)).Error);
        }

        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task Only_Who_Can_Change_The_Menu_Should_See_The_Open_Invitations ()
    {
        _menu.Invite(3, DateTimeOffset.UtcNow.AddDays(-8), Resources);
        var created = (await Menus(Owner).InviteAsync(_menu.Id, 4, None)).Value;
        MenuInvitationGetDto[] open = [new(4, created.ExpiresAt)];

        foreach (var (user, expected) in new[] { (Owner, open), (Boris with { IsAdmin = true }, open), (Anna, []) })
            Assert.Equal(expected, (await Menus(user).GetByIdAsync(_menu.Id, None)).Value.Invitations);

        Assert.True((await Menus(Owner).CancelInvitationAsync(_menu.Id, 4, None)).IsSuccess);
        Assert.Empty((await Menus(Owner).GetByIdAsync(_menu.Id, None)).Value.Invitations);
        Assert.StartsWith(NotFound, (await Invitations(Boris).GetAsync(created.Code, None)).Error);
    }

    [Fact]
    public async Task Others_Should_Not_Invite_Or_Cancel ()
    {
        foreach (var (user, error) in new[] { (Anna, OwnerOnly), (Boris, $"Element with Id={_menu.Id} does not exist.") })
        {
            Result[] results = [await Menus(user).InviteAsync(_menu.Id, 4, None), await Menus(user).CancelInvitationAsync(_menu.Id, 4, None)];
            Assert.All(results, result => Assert.Equal(error, result.Error));
        }

        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }
}
