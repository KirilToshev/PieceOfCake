using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.MenuFeature.Services;

public class MenuPeopleTests : TestsBase
{
    private const string OwnerOnly = "Menu can only be changed or deleted by its owner or an administrator.";

    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly TestUser Owner = new(Guid.NewGuid());
    private static readonly TestUser Anna = new(Guid.NewGuid());
    private static readonly TestUser Boris = new(Guid.NewGuid());

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly Menu _menu;

    public MenuPeopleTests ()
    {
        _menu = Menu.Create(
            Owner.Id, DateTime.Now, DateTime.Now, 3, [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources).Value;
        _menu.LinkPeople([Anna.Id], Resources);

        _unitOfWork.MenuRepository.GetByIdAsync(_menu.Id, None).Returns(_menu);
        _unitOfWork.UserRepository.FindIdsAsync(default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, Guid> { ["boris@example.com"] = Boris.Id });
        _unitOfWork.UserRepository.GetEmailsAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, string>
        {
            [Owner.Id] = "owner@example.com", [Anna.Id] = "anna@example.com", [Boris.Id] = "boris@example.com"
        });
    }

    private MenuService Service (TestUser user) => new(Resources, _unitOfWork, user);

    [Fact]
    public async Task Linked_People_Should_See_The_Menu_And_Each_Other ()
    {
        MenuPersonGetDto owner = new(1, "owner@example.com"), anna = new(2, "anna@example.com");

        var forOwner = (await Service(Owner).GetByIdAsync(_menu.Id, None)).Value;
        Assert.Equal([owner, anna], forOwner.People);
        Assert.True(forOwner.CanChange);

        var forAnna = (await Service(Anna).GetByIdAsync(_menu.Id, None)).Value;
        Assert.Equal([owner, anna], forAnna.People);
        Assert.False(forAnna.CanChange);

        var forAdmin = (await Service(Boris with { IsAdmin = true }).GetByIdAsync(_menu.Id, None)).Value;
        Assert.Equal([owner, anna], forAdmin.People);
        Assert.True(forAdmin.CanChange);

        Assert.True((await Service(Boris).GetByIdAsync(_menu.Id, None)).IsFailure);
    }

    [Fact]
    public async Task Linked_People_Should_Not_Change_The_Menu ()
    {
        var service = Service(Anna);
        var update = new MenuUpdateDto { Id = _menu.Id, StartDate = DateTime.Now, EndDate = DateTime.Now, NumberOfPeople = 3 };

        Result[] results =
        [
            await service.UpdateAsync(update, None),
            await service.GenerateDishesListAsync(_menu.Id, None),
            await service.DeleteAsync(_menu.Id, None),
            await service.LinkPeopleAsync(_menu.Id, new(["boris@example.com"]), None),
            await service.UnlinkPeopleAsync(_menu.Id, new(["owner@example.com"]), None),
            await service.UnlinkPeopleAsync(_menu.Id, new(["owner@example.com", "anna@example.com"]), None)
        ];

        Assert.All(results, result => Assert.Equal(OwnerOnly, result.Error));
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task Linked_People_Should_Be_Able_To_Leave ()
    {
        Assert.True((await Service(Anna).UnlinkPeopleAsync(_menu.Id, new(["Anna@example.com"]), None)).IsSuccess);

        Assert.Equal([new MenuPerson(1, Owner.Id)], _menu.People);
        await _unitOfWork.Received(1).SaveAsync(None);
        Assert.True((await Service(Anna).GetByIdAsync(_menu.Id, None)).IsFailure);
    }

    [Fact]
    public async Task Owner_Should_Link_People_By_Email ()
    {
        var service = Service(Owner);

        var unknown = await service.LinkPeopleAsync(_menu.Id, new(["boris@example.com", "x@example.com", "y@example.com"]), None);
        Assert.Equal("There is no account with the email address x@example.com, y@example.com.", unknown.Error);

        var tooMany = await service.LinkPeopleAsync(_menu.Id, new(Enumerable.Repeat("boris@example.com", 21).ToArray()), None);
        Assert.Equal("A menu can't be for more than 20 people.", tooMany.Error);
        Assert.Equal(2, _menu.People.Count);

        var linked = await service.LinkPeopleAsync(_menu.Id, new(["boris@example.com"]), None);
        Assert.Contains(new MenuPersonGetDto(3, "boris@example.com"), linked.Value.People);
        await _unitOfWork.Received(1).SaveAsync(None);
    }

    [Fact]
    public async Task Strangers_Should_Not_Notice_The_Menu ()
    {
        Result[] results =
        [
            await Service(Boris).LinkPeopleAsync(_menu.Id, new(["boris@example.com"]), None),
            await Service(Boris).UnlinkPeopleAsync(_menu.Id, new(["anna@example.com"]), None)
        ];

        Assert.All(results, result => Assert.Equal($"Element with Id={_menu.Id} does not exists.", result.Error));
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }
}
