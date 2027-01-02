using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Calendar;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.Entities;

/// <summary>
/// The owner shuffles until they like the menu. Here it has two people and four days, and each dish is enough for one meal of both.
/// </summary>
public class MenuShuffleTests : TestsBase
{
    private static readonly DateTime Start = new(2026, 1, 1);
    private static readonly DateOnly FirstDay = DateOnly.FromDateTime(Start);
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly MealOfTheDayType _lunch;
    private readonly IDishRepository _dishRepository = Substitute.For<IDishRepository>();
    private readonly List<Dish> _library;
    private readonly Menu _menu;

    public MenuShuffleTests ()
    {
        _lunch = GetRequiredService<IMealOfTheDayTypeFakes>().Lunch;
        _library = Enumerable.Range(1, 12).Select(x => NewDish($"Dish {x}", _ownerId)).ToList();
        _dishRepository.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(call => _library.Where(call.Arg<Specification<Dish>>().IsSatisfiedBy).ToArray());
        _menu = Menu.Create(
            _ownerId, Start, Start.AddDays(3), [MenuPerson.ForUser(_ownerId)], [_lunch], Resources, numberOfPeople: 2).Value;
    }

    private Dish NewDish (string name, Guid? ownerId, byte servingSize = 2) =>
        Dish.Create(ownerId, name, "Description", servingSize, [_lunch], GetRequiredService<IDishFakes>().Lunch().Ingredients, Resources).Value;

    private Task<Result<MenuProposal>> Shuffle (
        IReadOnlyCollection<CalendarItem> shown, DateOnly today, params (int DayIndex, Guid DishId)[] selected) =>
        _menu.Shuffle(
            shown, selected.Select(x => (FirstDay.AddDays(x.DayIndex), x.DishId)).ToHashSet(), today, _dishRepository, Resources, None);

    private Task<Result<Menu>> Accept (IReadOnlyCollection<CalendarItem> proposal, DateOnly today) =>
        _menu.AcceptProposal(proposal, today, _dishRepository, Resources, None);

    /// <summary>
    /// The dish of each day. Both people have to eat the same.
    /// </summary>
    private static Guid[] Lunches (IEnumerable<CalendarItem> calendar) =>
        calendar.Select(day => Assert.Single(Assert.Single(day.MealOfTheDayTypes).Dishes.Select(x => x.Id).Distinct())).ToArray();

    private CalendarItem[] NewCalendar (params Guid[] lunches) => lunches.Select((dish, index) => new CalendarItem
    {
        Date = FirstDay.AddDays(index),
        MealOfTheDayTypes = [new() { Id = _lunch.Id, Dishes = [new() { Id = dish }, new() { Id = dish }] }]
    }).ToArray();

    [Fact]
    public async Task Selected_Dishes_Should_Stay_And_Others_Should_Make_Room_For_New_Ones ()
    {
        var first = (await Shuffle([], FirstDay)).Value;
        var before = Lunches(first.Calendar);
        Assert.Equal(4, before.Distinct().Count());
        Assert.Equal(before.Order(), first.Dishes.Select(x => x.Id).Order());

        // Enough dishes are left for two more shuffles, so what was refused doesn't come back.
        var second = Lunches((await Shuffle(first.Calendar, FirstDay, (1, before[1]), (3, before[3]))).Value.Calendar);
        Assert.Equal([before[1], before[3]], [second[1], second[3]]);
        Assert.Empty(before.Intersect([second[0], second[2]]));

        var withoutSelection = Lunches((await Shuffle(first.Calendar, FirstDay)).Value.Calendar);
        Assert.Empty(before.Intersect(withoutSelection));

        // Only a proposal.
        Assert.Empty(_menu.Calendar);
        Assert.Empty(_menu.Dishes);
    }

    [Fact]
    public async Task Selected_Dish_Should_Only_Stay_On_That_Day ()
    {
        var (soup, pie) = (_library[0].Id, _library[1].Id);

        var lunches = Lunches((await Shuffle(NewCalendar(soup, pie, soup, pie), FirstDay, (2, soup))).Value.Calendar);

        Assert.Equal(soup, lunches[2]);
        Assert.Empty(lunches.Where((_, index) => index != 2).Intersect([soup, pie]));
    }

    [Fact]
    public async Task Leftovers_Of_Dishes_That_Stay_Should_Be_Eaten_First ()
    {
        // Enough for two days. The other dishes are for one.
        var bigSoup = NewDish("Big soup", _ownerId, servingSize: 4);
        _library.Add(bigSoup);
        var (soup, pie) = (bigSoup.Id, _library[0].Id);
        var calendar = NewCalendar(soup, soup, pie, pie);

        var lunches = Lunches((await Shuffle(calendar, FirstDay, (0, soup))).Value.Calendar);
        Assert.Equal([soup, soup], lunches[..2]);
        Assert.Empty(lunches[2..].Intersect([soup, pie]));

        // On the day it is cooked it can be replaced, and then nothing is left of it.
        Assert.DoesNotContain(soup, Lunches((await Shuffle(calendar, FirstDay)).Value.Calendar));

        // The same for what is left of yesterday.
        Assert.True((await Accept(calendar, FirstDay)).IsSuccess);
        lunches = Lunches((await Shuffle([], FirstDay.AddDays(1))).Value.Calendar);
        Assert.Equal([soup, soup], lunches[..2]);
        Assert.Empty(lunches[2..].Intersect([soup, pie]));
    }

    [Fact]
    public async Task One_Dish_Should_Be_Replaced_On_One_Day ()
    {
        var bigSoup = NewDish("Big soup", _ownerId, servingSize: 4);
        _library.Add(bigSoup);
        var (soup, pie) = (bigSoup.Id, _library[0].Id);
        var calendar = NewCalendar(soup, soup, pie, pie);
        Task<Result<MenuProposal>> ShuffleDish (IReadOnlyCollection<CalendarItem> shown, int dayIndex, Guid dishId, int todayIndex = 0) => _menu.ShuffleDish(
            shown, FirstDay.AddDays(dayIndex), dishId, FirstDay.AddDays(todayIndex), _dishRepository, Resources, None);

        // Without a calendar there is no dish to replace.
        Assert.Equal("The menu was changed in the meantime. Load the page again.", (await ShuffleDish([], 1, soup)).Error);

        // Not by the soup that is left of the first day.
        var lunches = Lunches((await ShuffleDish(calendar, 1, soup)).Value.Calendar);
        Assert.Equal([soup, pie, pie], [lunches[0], lunches[2], lunches[3]]);
        Assert.DoesNotContain(lunches[1], new[] { soup, pie });

        // A day that is over stays as it is.
        Assert.True((await Accept(calendar, FirstDay)).IsSuccess);
        Assert.Equal(Lunches(calendar), Lunches((await ShuffleDish([], 0, soup, todayIndex: 1)).Value.Calendar));
    }

    [Fact]
    public async Task Days_Before_Today_Should_Stay_As_They_Are ()
    {
        var today = FirstDay.AddDays(2);
        // A new menu has nothing to keep, so it also gets dishes for the days that are over.
        var proposal = (await Shuffle([], today)).Value.Calendar;
        Assert.True((await Accept(proposal, today)).IsSuccess);
        var saved = Lunches(_menu.Calendar);
        Assert.Equal(Lunches(proposal), saved);

        // Without a proposal, people see the calendar of the menu.
        var shuffled = (await Shuffle([], today)).Value;
        Assert.Equal(saved[..2], Lunches(shuffled.Calendar)[..2]);
        Assert.Empty(saved.Intersect(Lunches(shuffled.Calendar)[2..]));
        Assert.Equal(4, shuffled.Dishes.Count);

        // Also when the app sends something else for these days, or leaves them out.
        var other = NewCalendar([.. _library.Select(x => x.Id).Except(saved).Take(4)]);
        foreach (var sent in new[] { other, other[2..] })
        {
            Assert.True((await Accept(sent, today)).IsSuccess);
            Assert.Equal([.. saved[..2], .. Lunches(other)[2..]], Lunches(_menu.Calendar));
            Assert.Equal(Lunches(_menu.Calendar).Order(), _menu.Dishes.Select(x => x.Id).Order());
        }
    }

    [Fact]
    public async Task Calendar_That_Does_Not_Fit_Should_Be_Refused ()
    {
        var id = _library[0].Id;
        var full = NewCalendar(id, id, id, id);
        CalendarItem With (params MealOfTheDayTypeInCalendar[] meals) => new() { Date = FirstDay, MealOfTheDayTypes = meals };
        MealOfTheDayTypeInCalendar meal = full[0].MealOfTheDayTypes.Single(),
            unknownMeal = new() { Id = Guid.NewGuid(), Dishes = meal.Dishes }, forOnePerson = new() { Id = _lunch.Id, Dishes = [new() { Id = id }] };

        foreach (var wrong in new CalendarItem[][]
        {
            full[1..], [.. full, new() { Date = FirstDay.AddDays(4), MealOfTheDayTypes = [meal] }],
            [With(), .. full[1..]], [With(meal, meal), .. full[1..]], [With(unknownMeal), .. full[1..]], [With(forOnePerson), .. full[1..]]
        })
        {
            const string error = "The menu was changed in the meantime. Load the page again.";
            Assert.Equal(error, (await Shuffle(wrong, FirstDay)).Error);
            Assert.Equal(error, (await Accept(wrong, FirstDay)).Error);
        }

        Assert.Empty(_menu.Calendar);
    }

    [Fact]
    public async Task Only_Dishes_For_This_Menu_Should_Be_Accepted ()
    {
        // Otherwise the owner could open the private recipe of someone else.
        var ofSomeoneElse = NewDish("Secret", Guid.NewGuid());
        _library.Add(ofSomeoneElse);
        var own = _library[0].Id;
        foreach (var unknown in new[] { ofSomeoneElse.Id, Guid.NewGuid() })
        {
            var calendar = NewCalendar(own, unknown, own, own);
            Assert.Equal("Some of these dishes are not available anymore. Shuffle again to replace them.", (await Accept(calendar, FirstDay)).Error);

            // A shuffle replaces it, also when it is selected.
            var shuffled = (await Shuffle(calendar, FirstDay, (0, own), (1, unknown))).Value;
            Assert.DoesNotContain(unknown, Lunches(shuffled.Calendar));
            Assert.True((await Accept(shuffled.Calendar, FirstDay)).IsSuccess);
        }
    }

    [Fact]
    public async Task Menu_Should_Keep_A_Dish_That_It_Can_No_Longer_Be_Planned_With ()
    {
        var calendar = NewCalendar([.. _library.Take(4).Select(x => x.Id)]);
        Assert.True((await Accept(calendar, FirstDay)).IsSuccess);
        // For example because its owner made it private again.
        var gone = _library[0];
        _library.Remove(gone);

        var shuffled = (await Shuffle([], FirstDay, (0, gone.Id))).Value;
        Assert.Equal(gone.Id, Lunches(shuffled.Calendar)[0]);
        Assert.Contains(gone, shuffled.Dishes);
        Assert.True((await Accept(shuffled.Calendar, FirstDay)).IsSuccess);

        // After the owner replaces it, it is gone for good.
        Assert.True((await Accept((await Shuffle([], FirstDay)).Value.Calendar, FirstDay)).IsSuccess);
        Assert.False((await Accept(calendar, FirstDay)).IsSuccess);
    }
}
