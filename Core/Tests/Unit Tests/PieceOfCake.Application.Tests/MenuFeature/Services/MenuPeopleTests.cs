using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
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
            Owner.Id, DateTime.Now, DateTime.Now, [MenuPerson.ForUser(Owner.Id), MenuPerson.ForUser(Anna.Id)],
            [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources).Value;
        _menu.Update(DateTime.Now, DateTime.Now, 4, _menu.MealOfTheDayTypes, Resources);

        _unitOfWork.MenuRepository.GetByIdAsync(_menu.Id, None).Returns(_menu);
        _unitOfWork.UserRepository.FindIdByEmailAsync(default!, default).ReturnsForAnyArgs((Guid?)null);
        _unitOfWork.UserRepository.FindIdByEmailAsync("boris@example.com", None).Returns(Boris.Id);
        _unitOfWork.UserRepository.GetNamesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, string>
        {
            [Owner.Id] = "Owner", [Anna.Id] = "Anna", [Boris.Id] = "Boris"
        });
    }

    private MenuService Service (TestUser user) => new(Resources, _unitOfWork, user);

    [Fact]
    public async Task Linked_People_Should_See_The_Menu_And_Each_Other ()
    {
        MenuPersonGetDto owner = new(1, Owner.Id, "Owner"), anna = new(2, Anna.Id, "Anna");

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
        var update = new MenuUpdateDto { Id = _menu.Id, StartDate = DateTime.Now, EndDate = DateTime.Now, NumberOfPeople = 4 };

        Result[] results =
        [
            await service.UpdateAsync(update, None),
            await service.GenerateDishesListAsync(_menu.Id, None),
            await service.ShuffleCalendarAsync(_menu.Id, new() { Today = default }, None),
            await service.UpdateCalendarAsync(_menu.Id, new() { Today = default, Days = [] }, None),
            await service.DeleteAsync(_menu.Id, None),
            await service.AddPersonAsync(_menu.Id, new(Name: "Maria"), None),
            await service.RemovePersonAsync(_menu.Id, 1, None),
            await service.RemovePersonAsync(_menu.Id, 3, None)
        ];

        Assert.All(results, result => Assert.Equal(OwnerOnly, result.Error));
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task Linked_People_Should_Be_Able_To_Leave ()
    {
        Assert.True((await Service(Anna).RemovePersonAsync(_menu.Id, 2, None)).IsSuccess);

        Assert.Equal(Owner.Id, Assert.Single(_menu.People).UserId);
        await _unitOfWork.Received(1).SaveAsync(None);
        Assert.True((await Service(Anna).GetByIdAsync(_menu.Id, None)).IsFailure);
    }

    [Fact]
    public async Task Owner_Should_Add_People_By_Email_Or_Name ()
    {
        foreach (var (dto, error) in new (MenuPersonAddDto, string)[]
        {
            (new("unknown@example.com"), "There is no account with the email address unknown@example.com."),
            (new("boris@example.com", "Boris"), "Each person needs either a user or a name."), (new(), "Each person needs either a user or a name.")
        })
            Assert.Equal(error, (await Service(Owner).AddPersonAsync(_menu.Id, dto, None)).Error);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);

        await Service(Owner).AddPersonAsync(_menu.Id, new("boris@example.com"), None);
        var added = await Service(Owner).AddPersonAsync(_menu.Id, new(Name: "Maria"), None);

        Assert.Equal(
            [new MenuPersonGetDto(3, Boris.Id, "Boris"), new MenuPersonGetDto(4, null, "Maria")],
            added.Value.People.Skip(2));
        await _unitOfWork.Received(2).SaveAsync(None);
    }

    [Fact]
    public async Task Everyone_Should_Only_Get_Their_Own_Meals ()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var lunch = _menu.MealOfTheDayTypes.Single();
        var dinner = GetRequiredService<IMealOfTheDayTypeFakes>().Dinner;
        MealOfTheDayType.Arrange([lunch, dinner]);
        var dishFakes = GetRequiredService<IDishFakes>();
        _unitOfWork.DishRepository.GetAsync(default!, default).ReturnsForAnyArgs(
        [
            dishFakes.Create("Soup", servingSize: 1, mealOfTheDayTypes: [lunch]), dishFakes.Create("Pie", servingSize: 1, mealOfTheDayTypes: [lunch]),
            dishFakes.Create("Stew", servingSize: 1, mealOfTheDayTypes: [dinner])
        ]);
        // The owner doesn't eat from this one.
        var forAnna = Menu.Create(
            Owner.Id, DateTime.Now, DateTime.Now, [MenuPerson.ForUser(Anna.Id)], [lunch, dinner], Resources, "Holiday").Value;
        var withoutOwner = Menu.Create(null, DateTime.Now, DateTime.Now, [MenuPerson.ForUser(Owner.Id)], [lunch], Resources).Value;
        Menu[] menus = [_menu, forAnna, withoutOwner];
        foreach (var menu in menus)
            Assert.True((await menu.GenerateCalendar(_unitOfWork.DishRepository, Resources, None)).IsSuccess);
        _unitOfWork.MenuRepository.GetAsync(default!, default).ReturnsForAnyArgs(
            call => menus.Where(call.Arg<Specification<Menu>>().IsSatisfiedBy).ToArray());

        async Task<IEnumerable<(MenuTitleDto, string)>> Meals (TestUser user, DateOnly date) =>
            (await Service(user).GetMyMealsAsync(date, None)).Select(x =>
                (x.Menu, string.Join(", ", x.Meals.Select(meal => $"{meal.MealOfTheDayType.Name}: {meal.Dish.Name}"))));
        MenuTitleDto Title (Menu menu, UserNameDto? owner, string? name = null) =>
            new() { Id = menu.Id, Owner = owner, StartDate = today, EndDate = today, Name = name };
        string lunchName = lunch.Name, dinnerName = dinner.Name;
        var owner = new UserNameDto(Owner.Id, "Owner");

        // Chance decides who gets the soup and who the pie, but it is another dish for each place.
        string LunchOf (Menu menu, int place)
        {
            var id = Assert.Single(menu.Calendar).MealOfTheDayTypes.Single(x => x.Id == lunch.Id).Dishes.ElementAt(place - 1).Id;
            return $"{lunchName}: {menu.Dishes.Single(x => x.Id == id).Name.Value}";
        }
        Assert.NotEqual(LunchOf(_menu, 1), LunchOf(_menu, 2));
        Assert.Equal(
            [(Title(_menu, owner), LunchOf(_menu, 1)), (Title(withoutOwner, null), LunchOf(withoutOwner, 1))],
            await Meals(Owner, today));
        Assert.Equal(
            [
                (Title(_menu, owner), LunchOf(_menu, 2)),
                (Title(forAnna, owner, "Holiday"), $"{LunchOf(forAnna, 1)}, {dinnerName}: Stew")
            ],
            await Meals(Anna, today));
        Assert.Empty(await Meals(Anna, today.AddDays(1)));
        Assert.Empty(await Meals(Boris with { IsAdmin = true }, today));
    }

    [Fact]
    public async Task Strangers_Should_Not_Notice_The_Menu ()
    {
        Result[] results =
        [
            await Service(Boris).AddPersonAsync(_menu.Id, new("boris@example.com"), None),
            await Service(Boris).RemovePersonAsync(_menu.Id, 2, None)
        ];

        Assert.All(results, result => Assert.Equal($"Element with Id={_menu.Id} does not exist.", result.Error));
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }
}
