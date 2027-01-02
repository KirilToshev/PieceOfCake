using NSubstitute;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.CalculationStrategies;
using PieceOfCake.Core.MenuFeature.Calendar;
using PieceOfCake.Tests.Common;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.CalculationStrategies;

public class DefaultMenuCalculationStrategyTests : TestsBase
{
    private IDishFakes _dishFakes;
    private ITimePeriodFakes _timePeriodFakes;
    private IMealOfTheDayTypeFakes _mealOfTheDayTypeFakes;

    /// <summary>
    /// Always gives 0, so the dishes stay in the order of the test.
    /// </summary>
    private readonly Random _sameOrder = Substitute.For<Random>();
    private readonly HashSet<Guid> _nothingRefused = [];

    public DefaultMenuCalculationStrategyTests() 
    {
        
        _dishFakes = GetRequiredService<IDishFakes>();
        _timePeriodFakes = GetRequiredService<ITimePeriodFakes> ();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes> ();
    }

    [Fact]
    public void Calculate_Should_Only_Name_The_Meals_Without_Dishes ()
    {
        var breakfastDish = _dishFakes.Breakfast();
        var dishes = new[] { breakfastDish };
        ushort numberOfPeople = 1;

        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.OneDay,
            numberOfPeople,
            new[]
            {
                _mealOfTheDayTypeFakes.Breakfast,
                _mealOfTheDayTypeFakes.Lunch,
                _mealOfTheDayTypeFakes.Dinner
            });

        var sut = new DefaultMenuCalculationStrategy(Resources, _sameOrder);
        var result = sut.Calculate(menuCalendar, dishes, _nothingRefused);

        Assert.True(result.IsFailure);
        Assert.Equal($"Add a dish for these meals first: {_mealOfTheDayTypeFakes.Lunch.Name}, {_mealOfTheDayTypeFakes.Dinner.Name}.", result.Error);
    }

    [Fact]
    public void Calculate_Should_Return_Error_When_There_Are_No_Dishes ()
    {
        ushort numberOfPeople = 1;
        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.OneDay,
            numberOfPeople,
            new[] { _mealOfTheDayTypeFakes.Lunch });

        var sut = new DefaultMenuCalculationStrategy(Resources, _sameOrder);
        var result = sut.Calculate(menuCalendar, [], _nothingRefused);

        Assert.True(result.IsFailure);
        Assert.Equal($"Add a dish for these meals first: {_mealOfTheDayTypeFakes.Lunch.Name}.", result.Error);
    }

    [Fact]
    public void Calculate_Should_Fill_Calendar_For_One_Day_With_Breakfast_For_One_Person ()
    {
        var breakfastDish = _dishFakes.Breakfast(2);
        var lunchDish = _dishFakes.Lunch(2);
        var dishes = new[] { breakfastDish, lunchDish };
        ushort numberOfPeople = 1;

        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.OneDay,
            numberOfPeople,
            new[]
            {
                _mealOfTheDayTypeFakes.Breakfast
            });

        var sut = new DefaultMenuCalculationStrategy(Resources, _sameOrder);
        var result = sut.Calculate(menuCalendar, dishes, _nothingRefused);

        Assert.Single(result.Value);
        var calendarItem = result.Value.FirstOrDefault()!;
        Assert.Equal(_timePeriodFakes.OneDay.StartDate, calendarItem.Date);
        Assert.Equal(_timePeriodFakes.OneDay.EndDate, calendarItem.Date);
        Assert.Single(calendarItem.MealOfTheDayTypes);
        var calendarMealOfTheDayType = calendarItem.MealOfTheDayTypes.FirstOrDefault()!;
        Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Id, calendarMealOfTheDayType.Id);
        Assert.Equal(numberOfPeople, calendarMealOfTheDayType.Dishes.Count());
        var dish = calendarMealOfTheDayType.Dishes.FirstOrDefault()!;
        Assert.Equal(breakfastDish.Id, dish.Id);
    }

    /// <summary>
    ///  |----------Breakfast----------|------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |1.Person 1                   |
    /// a|  breakfastDish              |  lunchDish                  |  dinnerDish                 |
    /// y|2.Person 2                   |2.Person 2                   |2.Person 2                   |
    /// 1|  breakfastDish              |  lunchDish                  |  dinnerDish                 |
    /// -|----------Breakfast----------|------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |1.Person 1                   |
    /// a|  breakfastDish              |  lunchDish                  |  dinnerDish                 |
    /// y|2.Person 2                   |2.Person 2                   |2.Person 2                   |
    /// 2|  breakfastDish              |  lunchDish                  |  dinnerDish                 |
    /// -|-----------------------------|-----------------------------|-----------------------------|
    /// </summary>
    [Fact]
    public void Calculate_Should_Fill_Calendar_For_Two_Days_With_Breakfast_Lunch_And_Dinner_For_Two_People ()
    {
        var breakfastDish = _dishFakes.Breakfast(2);
        var lunchDish = _dishFakes.Lunch(2);
        var dinnerDish = _dishFakes.Dinner(2);
        var dishes = new[] { breakfastDish, lunchDish, dinnerDish };
        ushort numberOfPeople = 2;

        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.TwoDays,
            numberOfPeople,
            new[]
            {
                _mealOfTheDayTypeFakes.Breakfast,
                _mealOfTheDayTypeFakes.Lunch,
                _mealOfTheDayTypeFakes.Dinner
            });

        int dishesServingsIndex = 0;
        var expectedServings = new[]
        {
            breakfastDish,
            breakfastDish,
            lunchDish,
            lunchDish,
            dinnerDish,
            dinnerDish,
            breakfastDish,
            breakfastDish,
            lunchDish,
            lunchDish,
            dinnerDish,
            dinnerDish
        };

        var sut = new DefaultMenuCalculationStrategy(Resources, _sameOrder);
        var result = sut.Calculate(menuCalendar, dishes, _nothingRefused);

        Assert.Equal(2, result.Value.Count());
        foreach ( var calendarItem in result.Value )
        {
            Assert.True(_timePeriodFakes.TwoDays.IsInPeriod(calendarItem.Date));
            Assert.Equal(3, calendarItem.MealOfTheDayTypes.Count());
            foreach (var calendarMealOfTheDayType in calendarItem.MealOfTheDayTypes)
            {
                Assert.Contains(menuCalendar.MealOfTheDayTypes, x => x.Id == calendarMealOfTheDayType.Id);
                Assert.Equal(2, calendarMealOfTheDayType.Dishes.Count());
                foreach (var dish in calendarMealOfTheDayType.Dishes)
                {
                    Assert.Equal(expectedServings[dishesServingsIndex].Name.Value, dishes.First(x => x.Id == dish.Id).Name.Value);
                    dishesServingsIndex++;
                }
            }
        }
    }

    /// <summary>
    ///  |------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |
    /// a|  lunchAndDinnerDish3Servings|  lunchAndDinnerDish3Servings|
    /// y|2.Person 2                   |2.Person 2                   |
    /// 1|  lunchAndDinnerDish3Servings|  lunchAndDinnerDish2Servings|
    /// -|------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |
    /// a|  lunchAndDinnerDish2Servings|  lunchAndDinnerDish3Servings|
    /// y|2.Person 2                   |2.Person 2                   |
    /// 2|  lunchAndDinnerDish3Servings|  lunchAndDinnerDish3Servings|
    /// -|------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |
    /// a|  lunchAndDinnerDish2Servings|  dinnerDish                 |
    /// y|2.Person 2                   |2.Person 2                   |
    /// 3|  lunchAndDinnerDish2Servings|  dinnerDish                 |
    /// -|-----------------------------|-----------------------------|
    /// </summary>                     
    [Fact]
    public void Calculate_Should_Fill_Calendar_For_Two_Days_With_Lunch_And_Dinner_For_Two_People ()
    {
        var lunchAndDinnerDish3Servings = _dishFakes.LunchAndDinner(TestsConstants.Dishes.LUNCH_AND_DINNER_DISH + "with 3 servings", 3);
        var lunchAndDinnerDish2Servings = _dishFakes.LunchAndDinner(TestsConstants.Dishes.LUNCH_AND_DINNER_DISH + "with 2 servings", 2);
        var dinnerDish = _dishFakes.Dinner(1);
        var dishes = new[] { lunchAndDinnerDish3Servings, lunchAndDinnerDish2Servings, dinnerDish };
        ushort numberOfPeople = 2;

        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.ThreeDays,
            numberOfPeople,
            new[]
            {
                _mealOfTheDayTypeFakes.Lunch,
                _mealOfTheDayTypeFakes.Dinner
            });

        var sut = new DefaultMenuCalculationStrategy(Resources, _sameOrder);
        var result = sut.Calculate(menuCalendar, dishes, _nothingRefused);
        int dishesServingsIndex = 0;
        var expectedServings = new[]
        {
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish2Servings,
            lunchAndDinnerDish2Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish2Servings,
            lunchAndDinnerDish2Servings,
            dinnerDish,
            dinnerDish,
        };

        Assert.Equal(3, result.Value.Count());
        foreach (var calendarItem in result.Value)
        {
            Assert.True(_timePeriodFakes.ThreeDays.IsInPeriod(calendarItem.Date));
            Assert.Equal(2, calendarItem.MealOfTheDayTypes.Count());
            foreach (var calendarMealOfTheDayType in calendarItem.MealOfTheDayTypes)
            {
                Assert.Contains(menuCalendar.MealOfTheDayTypes, x => x.Id == calendarMealOfTheDayType.Id);
                Assert.Equal(2, calendarMealOfTheDayType.Dishes.Count());
                foreach (var dish in calendarMealOfTheDayType.Dishes)
                {
                    Assert.Equal(expectedServings[dishesServingsIndex].Name.Value, dishes.First(x => x.Id == dish.Id).Name.Value);
                    dishesServingsIndex++;
                }
            }
        }
    }

    /// <summary>
    ///  |------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |
    /// a|  lunchAndDinnerDish1        |  lunchAndDinnerDish2        |
    /// y|2.Person 2                   |2.Person 2                   |
    /// 1|  lunchAndDinnerDish2        |  dinnerDish                 |
    /// -|-----------------------------|-----------------------------|
    /// </summary>
    [Fact]
    public void Calculate_Should_Fill_Calendar_For_One_Day_With_Lunch_And_Dinner_For_Two_People ()
    {
        var lunchAndDinnerDish1 = _dishFakes.LunchAndDinner(TestsConstants.Dishes.LUNCH_AND_DINNER_DISH + "1", 1);
        var lunchAndDinnerDish2 = _dishFakes.LunchAndDinner(TestsConstants.Dishes.LUNCH_AND_DINNER_DISH + "2", 2);
        var dinnerDish = _dishFakes.Dinner(1);
        var dishes = new[] { lunchAndDinnerDish1, lunchAndDinnerDish2, dinnerDish };
        ushort numberOfPeople = 2;

        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.OneDay,
            numberOfPeople,
            new[]
            {
                _mealOfTheDayTypeFakes.Lunch,
                _mealOfTheDayTypeFakes.Dinner
            });

        var sut = new DefaultMenuCalculationStrategy(Resources, _sameOrder);
        var result = sut.Calculate(menuCalendar, dishes, _nothingRefused);
        int dishesServingsIndex = 0;
        var expectedServings = new[]
        {
            lunchAndDinnerDish1,
            lunchAndDinnerDish2,
            lunchAndDinnerDish2,
            dinnerDish
        };

        Assert.Single(result.Value);
        foreach (var calendarItem in result.Value)
        {
            Assert.True(_timePeriodFakes.ThreeDays.IsInPeriod(calendarItem.Date));
            Assert.Equal(2, calendarItem.MealOfTheDayTypes.Count());
            foreach (var calendarMealOfTheDayType in calendarItem.MealOfTheDayTypes)
            {
                Assert.Contains(menuCalendar.MealOfTheDayTypes, x => x.Id == calendarMealOfTheDayType.Id);
                Assert.Equal(2, calendarMealOfTheDayType.Dishes.Count());
                foreach (var dish in calendarMealOfTheDayType.Dishes)
                {
                    Assert.Equal(expectedServings[dishesServingsIndex].Name.Value, dishes.First(x => x.Id == dish.Id).Name.Value);
                    dishesServingsIndex++;
                }
            }
        }
    }

    /// <summary>
    /// One person, one meal a day and one serving for each dish, so the result is a dish for each of the three days.
    /// </summary>
    private string PlanThreeLunches (Dish? onFirstDay, Dish[] dishes, params Dish[] refused)
    {
        var (period, lunch) = (_timePeriodFakes.ThreeDays, _mealOfTheDayTypeFakes.Lunch);
        var calendar = new MenuCalendar(period, 1, [lunch]);
        calendar[period.StartDate, lunch.Id, 0] = onFirstDay;

        var result = new DefaultMenuCalculationStrategy(Resources, _sameOrder)
            .Calculate(calendar, dishes, refused.Select(x => x.Id).ToHashSet());

        var names = dishes.Append(onFirstDay).OfType<Dish>().DistinctBy(x => x.Id).ToDictionary(x => x.Id, x => x.Name.Value);
        return string.Join(", ", result.Value.Select(day => names[Assert.Single(Assert.Single(day.MealOfTheDayTypes).Dishes).Id]));
    }

    [Fact]
    public void Kept_Dishes_Should_Stay_And_Refused_Ones_Should_Come_Last ()
    {
        Dish NewLunch (string name) => _dishFakes.Create(name, servingSize: 1, mealOfTheDayTypes: [_mealOfTheDayTypeFakes.Lunch]);
        var (soup, pie, stew, salad) = (NewLunch("Soup"), NewLunch("Pie"), NewLunch("Stew"), NewLunch("Salad"));

        // New dishes come before the kept one and the refused one.
        Assert.Equal("Soup, Stew, Salad", PlanThreeLunches(soup, [pie, soup, stew, salad], refused: pie));
        // The kept one is another dish for this meal, so it also comes before the refused one.
        Assert.Equal("Soup, Stew, Soup", PlanThreeLunches(soup, [pie, soup, stew], refused: pie));
        // After all others had their turn the refused one is back, so nobody eats the same all week.
        Assert.Equal("Soup, Soup, Pie", PlanThreeLunches(soup, [pie, soup], refused: pie));
        Assert.Equal("Stew, Pie, Soup", PlanThreeLunches(null, [pie, soup, stew], refused: [pie, soup]));
        Assert.Equal("Pie, Pie, Pie", PlanThreeLunches(null, [pie], refused: pie));
        // A menu can have a dish that it may no longer be planned with.
        Assert.Equal("Soup, Pie, Stew", PlanThreeLunches(soup, [pie, stew]));
    }

    [Theory]
    // Two servings. The second one is eaten on the next day, although the soup was refused there.
    [InlineData(2, "Soup, -, -", "Soup, Soup, Pie")]
    // Also when a later day kept the soup. It is cooked again then, and that gives leftovers too.
    [InlineData(2, "Soup, -, Soup, -", "Soup, Soup, Soup, Soup")]
    // When there is enough for the later day, it isn't cooked again.
    [InlineData(3, "Soup, -, Soup, -", "Soup, Soup, Soup, Pie")]
    // When the next day kept another dish, they are for the first day that is free.
    [InlineData(2, "Soup, Pie, -, -", "Soup, Pie, Soup, Stew")]
    [InlineData(1, "Soup, -, Soup, -", "Soup, Pie, Soup, Stew")]
    public void Leftovers_Of_Kept_Dishes_Should_Be_Eaten_First (byte servings, string kept, string expected)
    {
        Dish NewLunch (string name, byte servingSize) =>
            _dishFakes.Create(name, servingSize: servingSize, mealOfTheDayTypes: [_mealOfTheDayTypeFakes.Lunch]);
        var (soup, pie, stew) = (NewLunch("Soup", servings), NewLunch("Pie", 1), NewLunch("Stew", 1));
        var dishes = new[] { soup, pie, stew };
        var days = kept.Split(", ");
        var (period, lunch) = (_timePeriodFakes.Create(days.Length - 1), _mealOfTheDayTypeFakes.Lunch);
        var calendar = new MenuCalendar(period, 1, [lunch]);
        foreach (var (index, day) in days.Index())
            calendar[period.StartDate.AddDays(index), lunch.Id, 0] = dishes.SingleOrDefault(x => x.Name == day);

        var result = new DefaultMenuCalculationStrategy(Resources, _sameOrder).Calculate(calendar, dishes, new HashSet<Guid> { soup.Id });

        var names = dishes.ToDictionary(x => x.Id, x => x.Name.Value);
        Assert.Equal(expected, string.Join(", ", result.Value.Select(day => names[day.MealOfTheDayTypes.Single().Dishes.Single().Id])));
    }

    [Fact]
    public void Kept_Dish_With_Too_Few_Servings_Should_Be_Cooked_Again ()
    {
        Dish NewLunch (string name, byte servingSize) =>
            _dishFakes.Create(name, servingSize: servingSize, mealOfTheDayTypes: [_mealOfTheDayTypeFakes.Lunch]);
        var (soup, pie, stew) = (NewLunch("Soup", 2), NewLunch("Pie", 1), NewLunch("Stew", 1));
        var (period, lunch) = (_timePeriodFakes.TwoDays, _mealOfTheDayTypeFakes.Lunch);
        var calendar = new MenuCalendar(period, 3, [lunch]);
        foreach (var personIndex in Enumerable.Range(0, 3))
            calendar[period.StartDate, lunch.Id, personIndex] = soup;

        var days = new DefaultMenuCalculationStrategy(Resources, _sameOrder).Calculate(calendar, [soup, pie, stew], _nothingRefused).Value
            .Select(day => day.MealOfTheDayTypes.Single().Dishes.Select(x => x.Id));

        // Three of the four servings are eaten on the first day, so one is left.
        Assert.Equal([[soup.Id, soup.Id, soup.Id], [soup.Id, pie.Id, stew.Id]], days);
    }

    [Fact]
    public void Replaced_Dish_Should_Make_Room_For_One_Other_Dish ()
    {
        var (lunch, dinner) = (_mealOfTheDayTypeFakes.Lunch, _mealOfTheDayTypeFakes.Dinner);
        Dish NewDish (string name, params MealOfTheDayType[] mealTypes) => _dishFakes.Create(name, servingSize: 1, mealOfTheDayTypes: mealTypes);
        var (soup, stew, rice, pie) =
            (NewDish("Soup", lunch, dinner), NewDish("Stew", lunch, dinner), NewDish("Rice", dinner), NewDish("Pie", lunch));
        string Replace (params Dish[] dishes)
        {
            // The second person eats rice for dinner. All other places need another dish.
            var period = _timePeriodFakes.OneDay;
            var calendar = new MenuCalendar(period, 2, [lunch, dinner]);
            calendar[period.StartDate, dinner.Id, 1] = rice;
            var result = new DefaultMenuCalculationStrategy(Resources, _sameOrder).Replace(calendar, dishes, new HashSet<Guid> { soup.Id });
            return result.IsFailure ? result.Error : string.Join(", ", result.Value.Single().MealOfTheDayTypes
                .SelectMany(meal => meal.Dishes).Select(dish => new[] { soup, stew, rice, pie }.Single(x => x.Id == dish.Id).Name.Value));
        }

        // The same for everyone, although it has only one serving.
        Assert.Equal("Stew, Stew, Stew, Rice", Replace(soup, stew, pie));
        // It doesn't suit dinner, so that gets another one. The refused one only comes when there is nothing else.
        Assert.Equal("Pie, Pie, Stew, Rice", Replace(pie, stew, soup));
        Assert.Equal("Pie, Pie, Soup, Rice", Replace(soup, pie));
        Assert.Equal($"Add a dish for these meals first: {dinner.Name}.", Replace(pie));
    }

    [Fact]
    public void Order_Of_The_Dishes_Should_Be_Random ()
    {
        var dishes = Enumerable.Range(1, 9)
            .Select(x => _dishFakes.Create($"Dish {x}", servingSize: 1, mealOfTheDayTypes: [_mealOfTheDayTypeFakes.Lunch])).ToArray();
        string Plan (int seed) => string.Join(", ", new DefaultMenuCalculationStrategy(Resources, new Random(seed))
            .Calculate(new MenuCalendar(_timePeriodFakes.ThreeDays, 3, [_mealOfTheDayTypeFakes.Lunch]), dishes, _nothingRefused).Value
            .SelectMany(day => day.MealOfTheDayTypes).SelectMany(meal => meal.Dishes).Select(dish => dish.Id));

        Assert.Equal(Plan(1), Plan(1));
        Assert.Equal(5, Enumerable.Range(1, 5).Select(Plan).Distinct().Count());
    }
}
