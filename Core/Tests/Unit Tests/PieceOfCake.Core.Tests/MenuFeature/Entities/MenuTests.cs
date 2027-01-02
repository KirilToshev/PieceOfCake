using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.Enumerations;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.Entities;

public class MenuTests : TestsBase
{
    private IDishFakes _dishFakes;
    private IMealOfTheDayTypeFakes _mealOfTheDayTypeFakes;
    private IDishRepository _dishRepoMock;

    public MenuTests ()
    {
        _dishFakes = GetRequiredService<IDishFakes>();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes>();
        _dishRepoMock = Substitute.For<IDishRepository>();
    }

    private static MenuPerson[] NewUsers (int count) =>
        Enumerable.Range(0, count).Select(_ => MenuPerson.ForUser(Guid.NewGuid())).ToArray();

    [Fact]
    public void Create_Should_Return_User_Error_If_StartDate_Is_Bigger_Than_EndDate ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(-1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };

        var result = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal($"Start Date {startDate.ToShortDateString()} " +
            $"of a time period must be less than its End Date {endDate.ToShortDateString()}", result.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_There_Are_No_MealTypes ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[] { };

        var result = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal($"It is impossible to have a menu without at " +
            $"least one meal type.", result.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_MealTypes_Are_Not_Unique ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast,
            _mealOfTheDayTypeFakes.Breakfast
        };

        var result = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal($"Each meal can only be chosen once.", result.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_There_Are_No_People ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 0;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };

        var result = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal($"Menu should have one or more people.", result.Error);
    }

    [Theory]
    [InlineData(31, 20, null)]
    [InlineData(32, 20, "A menu can't be longer than 31 days.")]
    [InlineData(31, 21, "A menu can't be for more than 20 people.")]
    public void Create_And_Update_Should_Limit_Days_And_People (int days, ushort numberOfPeople, string? expectedError)
    {
        var startDate = new DateTime(2026, 1, 1);
        var endDate = startDate.AddDays(days - 1);
        var mealTypes = new[] { _mealOfTheDayTypeFakes.Breakfast };
        var menu = Menu.Create(Guid.NewGuid(), startDate, startDate, NewUsers(1), mealTypes, Resources).Value;

        var created = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);
        var updated = menu.Update(startDate, endDate, numberOfPeople, mealTypes, Resources);

        Assert.All([created, updated], result => Assert.Equal(expectedError, result.IsFailure ? result.Error : null));
        Assert.Equal(expectedError == null ? numberOfPeople : 1, menu.NumberOfPeople);
    }

    [Fact]
    public void Create_Should_Succseed_If_Data_Is_Valid ()
    {
        var expectedDaysDifference = 7;
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(6);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast,
            _mealOfTheDayTypeFakes.Lunch,
            _mealOfTheDayTypeFakes.Dinner
        };

        var result = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);

        Assert.True(result.IsSuccess);
        var menu = result.Value;
        Assert.Equal(numberOfPeople, menu.NumberOfPeople);
        Assert.Equal(DateOnly.FromDateTime(startDate), menu.Duration.StartDate);
        Assert.Equal(DateOnly.FromDateTime(endDate), menu.Duration.EndDate);
        Assert.Equal(expectedDaysDifference, menu.Duration.DaysDifference);
        Assert.Equal(MenuType.None, menu.Type);
        Assert.Equal(mealTypes, menu.MealOfTheDayTypes);
        Assert.Empty(menu.Calendar);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_StartDate_Is_Bigger_Than_EndDate ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };

        var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);
        var result = menu.Value.Update(startDate, endDate.AddDays(-2), numberOfPeople, mealTypes, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal($"Start Date {startDate.ToShortDateString()} " +
            $"of a time period must be less than its End Date {endDate.AddDays(-2).ToShortDateString()}", result.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_There_Are_No_MealTypes ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };

        var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);
        var result = menu.Value.Update(startDate, endDate, numberOfPeople, new MealOfTheDayType[] { }, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal($"It is impossible to have a menu without at " +
            $"least one meal type.", result.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_MealTypes_Are_Not_Unique ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };

        var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);
        var result = menu.Value.Update(
            startDate,
            endDate,
            numberOfPeople,
            new MealOfTheDayType[]
            {
                _mealOfTheDayTypeFakes.Breakfast,
                _mealOfTheDayTypeFakes.Breakfast
            },
            Resources);


        Assert.True(result.IsFailure);
        Assert.Equal($"Each meal can only be chosen once.", result.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_There_Are_No_People ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };

        var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);
        var result = menu.Value.Update(startDate, endDate, 0, mealTypes, Resources);


        Assert.True(result.IsFailure);
        Assert.Equal($"Menu should have one or more people.", result.Error);
    }

    [Fact]
    public void Update_Should_Succseed_If_Data_Is_Valid ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast
        };
        var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources);

        var expectedDaysDifference = 3;
        var expectedStartDate = startDate.AddDays(1);
        var expectedEndDate = expectedStartDate.AddDays(2);
        ushort expectedNumberOfPeople = 3;
        var expectedMealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Dinner,
            _mealOfTheDayTypeFakes.Lunch,
        };

        var result = menu.Value.Update(
            expectedStartDate,
            expectedEndDate,
            expectedNumberOfPeople,
            expectedMealTypes,
            Resources);

        Assert.True(result.IsSuccess);
        var updatedMenu = result.Value;
        Assert.Equal(expectedNumberOfPeople, updatedMenu.NumberOfPeople);
        Assert.Equal(expectedDaysDifference, updatedMenu.Duration.DaysDifference);
        Assert.Equal(MenuType.None, updatedMenu.Type);
        Assert.Equal(expectedMealTypes, updatedMenu.MealOfTheDayTypes);
        Assert.Empty(updatedMenu.Calendar);
    }

    [Fact]
    public async Task Update_Should_Only_Clear_The_Calendar_When_It_No_Longer_Fits ()
    {
        DateTime startDate = new(2026, 1, 1), endDate = new(2026, 1, 2);
        MealOfTheDayType breakfast = _mealOfTheDayTypeFakes.Breakfast, lunch = _mealOfTheDayTypeFakes.Lunch;
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(new Dish[] { _dishFakes.Breakfast(), _dishFakes.Lunch() }.AsReadOnly());

        async Task<Menu> Update (DateTime newStartDate, DateTime newEndDate, ushort numberOfPeople, params MealOfTheDayType[] mealTypes)
        {
            var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(2), [breakfast, lunch], Resources).Value;
            Assert.True((await menu.GenerateCalendar(_dishRepoMock, Resources, CancellationToken.None)).IsSuccess);
            Assert.True(menu.Update(newStartDate, newEndDate, numberOfPeople, mealTypes, Resources, "Holiday").IsSuccess);
            Assert.Equal("Holiday", menu.Name!.Value);
            return menu;
        }

        var renamed = await Update(startDate, endDate, 2, lunch, breakfast);
        Assert.Equal(2, renamed.Calendar.Count());
        Assert.Equal(2, renamed.Dishes.Count);

        foreach (var changed in new[]
        {
            await Update(startDate.AddDays(-1), endDate, 2, breakfast, lunch), await Update(startDate, endDate.AddDays(1), 2, breakfast, lunch),
            await Update(startDate, endDate, 3, breakfast, lunch), await Update(startDate, endDate, 2, breakfast)
        })
        {
            Assert.Empty(changed.Calendar);
            Assert.Empty(changed.Dishes);
        }
    }

    [Fact]
    public void Name_Should_Be_Optional ()
    {
        Result<Menu> Create (string? name) =>
            Menu.Create(Guid.NewGuid(), DateTime.Now, DateTime.Now, NewUsers(1), [_mealOfTheDayTypeFakes.Lunch], Resources, name);
        Result<Menu> Rename (string? name) =>
            Create("Old name").Bind(menu => menu.Update(DateTime.Now, DateTime.Now, 1, menu.MealOfTheDayTypes, Resources, name));

        foreach (var withName in new[] { Create, Rename })
        {
            foreach (var (name, expected) in new (string?, string?)[] { (null, null), (" ", null), (" Holiday ", "Holiday") })
                Assert.Equal(expected, withName(name).Value.Name?.Value);
            Assert.Equal("Menu name can't be longer than 50 characters.", withName(new string('a', 51)).Error);
        }
    }

    [Fact]
    public async Task GenerateCalendar_Should_Succseed_To_Fill_In_Calendar ()
    {
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(1);
        ushort numberOfPeople = 2;
        var mealTypes = new MealOfTheDayType[]
        {
            _mealOfTheDayTypeFakes.Breakfast,
            _mealOfTheDayTypeFakes.Lunch
        };
        var dishes = new Dish[]
        {
            _dishFakes.Breakfast(),
            _dishFakes.Lunch()
        };
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(dishes.AsReadOnly());

        var menu = Menu.Create(Guid.NewGuid(), startDate, endDate, NewUsers(numberOfPeople), mealTypes, Resources).Value;
        var result = await menu.GenerateCalendar(_dishRepoMock, Resources, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var dayOne = menu.Calendar.ToArray()[0];
        Assert.Equal(DateOnly.FromDateTime(startDate), dayOne.Date);
        var dayOneBreakfast = dayOne.MealOfTheDayTypes.ToArray()[0];
        var dayOneLunch = dayOne.MealOfTheDayTypes.ToArray()[1];
        Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Id, dayOneBreakfast.Id);
        Assert.Equal(_mealOfTheDayTypeFakes.Lunch.Id, dayOneLunch.Id);
        Assert.Equal(new Guid[] { _dishFakes.Breakfast().Id, _dishFakes.Breakfast().Id }, dayOneBreakfast.Dishes.Select(x => x.Id));
        Assert.Equal(new Guid[] { _dishFakes.Lunch().Id, _dishFakes.Lunch().Id }, dayOneLunch.Dishes.Select(x => x.Id));

        var dayTwo = menu.Calendar.ToArray()[1];
        Assert.Equal(DateOnly.FromDateTime(endDate), dayTwo.Date);
        var dayTwoBreakfast = dayTwo.MealOfTheDayTypes.ToArray()[0];
        var dayTwoLunch = dayTwo.MealOfTheDayTypes.ToArray()[1];
        Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Id, dayTwoBreakfast.Id);
        Assert.Equal(_mealOfTheDayTypeFakes.Lunch.Id, dayTwoLunch.Id);
        Assert.Equal(new Guid[] { _dishFakes.Breakfast().Id, _dishFakes.Breakfast().Id }, dayTwoBreakfast.Dishes.Select(x => x.Id));
        Assert.Equal(new Guid[] { _dishFakes.Lunch().Id, _dishFakes.Lunch().Id }, dayTwoLunch.Dishes.Select(x => x.Id));
    }

    [Fact]
    public async Task Menu_Should_Be_Planned_From_Public_Dishes_And_Those_Of_Its_Owner ()
    {
        var lunch = _mealOfTheDayTypeFakes.Lunch;
        Dish NewDish (string name, Guid? ownerId, bool isPublic = false)
        {
            var dish = Dish.Create(ownerId, name, "Description", 1, [lunch], _dishFakes.Lunch().Ingredients, Resources).Value;
            return isPublic ? dish.MakePublic(Resources, Substitute.For<IUnitOfWork>()) : dish;
        }

        Guid ownerId = Guid.NewGuid(), someoneElse = Guid.NewGuid();
        Dish[] dishes =
        [
            NewDish("Own", ownerId), NewDish("Of someone else", someoneElse), NewDish("Of a deleted account", null),
            NewDish("Public", someoneElse, isPublic: true), NewDish("Starting dish", null, isPublic: true)
        ];
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(call => dishes.Where(call.Arg<Specification<Dish>>().IsSatisfiedBy).ToArray());

        // Enough people for every dish.
        async Task<IEnumerable<string>> Plan (Guid? menuOwnerId)
        {
            var menu = Menu.Create(menuOwnerId, DateTime.Now, DateTime.Now, NewUsers(5), [lunch], Resources).Value;
            Assert.True((await menu.GenerateCalendar(_dishRepoMock, Resources, CancellationToken.None)).IsSuccess);
            return menu.Dishes.Select(x => x.Name.Value);
        }

        Assert.Equal(["Own", "Public", "Starting dish"], await Plan(ownerId));
        Assert.Equal(["Public", "Starting dish"], await Plan(null));
    }

    [Fact]
    public async Task Leftovers_Should_Go_To_The_Next_Meal_Of_The_Day ()
    {
        var (lunch, dinner) = (_mealOfTheDayTypeFakes.Lunch, _mealOfTheDayTypeFakes.Dinner);
        MealOfTheDayType.Arrange([lunch, dinner]);
        var (soup, stew) = (_dishFakes.LunchAndDinner("Soup", servingSize: 3), _dishFakes.LunchAndDinner("Stew", servingSize: 3));
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>()).Returns(new[] { soup, stew });
        var people = NewUsers(2);

        // The database can return the meal types in any order.
        var menu = Menu.Create(Guid.NewGuid(), DateTime.Now, DateTime.Now, people, [dinner, lunch], Resources).Value;
        Assert.True((await menu.GenerateCalendar(_dishRepoMock, Resources, CancellationToken.None)).IsSuccess);

        var meals = Assert.Single(menu.Calendar).MealOfTheDayTypes.ToList();
        Assert.Equal([lunch.Id, dinner.Id], meals.Select(x => x.Id));
        // Chance decides which of them comes first.
        var (first, second) = meals[0].Dishes.First().Id == soup.Id ? (soup, stew) : (stew, soup);
        Assert.Equal([first.Id, first.Id], meals[0].Dishes.Select(x => x.Id));
        Assert.Equal([first.Id, second.Id], meals[1].Dishes.Select(x => x.Id));

        // Another order later doesn't change who eats what.
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.Equal([(lunch, first), (dinner, second)], menu.GetMeals(people[1].UserId!.Value, today));
        MealOfTheDayType.Arrange([dinner, lunch]);
        Assert.Equal([(dinner, second), (lunch, first)], menu.GetMeals(people[1].UserId!.Value, today));
    }
}
