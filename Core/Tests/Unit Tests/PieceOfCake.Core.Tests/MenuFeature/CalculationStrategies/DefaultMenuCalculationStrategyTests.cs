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

    public DefaultMenuCalculationStrategyTests() 
    {
        
        _dishFakes = GetRequiredService<IDishFakes>();
        _timePeriodFakes = GetRequiredService<ITimePeriodFakes> ();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes> ();
    }

    [Fact]
    public void Calculate_Should_Error_Message_When_There_Are_No_Dishes_Of_MealType ()
    {
        var breakfastDish = _dishFakes.Breakfast();
        var dishes = new[] { breakfastDish };
        ushort numberOfPeople = 1;

        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.OneDay,
            numberOfPeople,
            new[]
            {
                _mealOfTheDayTypeFakes.Lunch,
                _mealOfTheDayTypeFakes.Dinner
            });

        var sut = new DefaultMenuCalculationStrategy(Resources);
        var result = sut.Calculate(menuCalendar, dishes);

        Assert.True(result.IsFailure);
        Assert.Equal($"There are not enough dishes of menu type {_mealOfTheDayTypeFakes.Lunch.Name},{_mealOfTheDayTypeFakes.Dinner.Name} to complete your menu.", result.Error);
    }

    [Fact]
    public void Calculate_Should_Return_Error_When_There_Are_No_Dishes ()
    {
        ushort numberOfPeople = 1;
        var menuCalendar = new MenuCalendar(
            _timePeriodFakes.OneDay,
            numberOfPeople,
            new[] { _mealOfTheDayTypeFakes.Lunch });

        var sut = new DefaultMenuCalculationStrategy(Resources);
        var result = sut.Calculate(menuCalendar, []);

        Assert.True(result.IsFailure);
        Assert.Equal($"There are not enough dishes of menu type {_mealOfTheDayTypeFakes.Lunch.Name} to complete your menu.", result.Error);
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

        var sut = new DefaultMenuCalculationStrategy(Resources);
        var result = sut.Calculate(menuCalendar, dishes);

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

        var sut = new DefaultMenuCalculationStrategy(Resources);
        var result = sut.Calculate(menuCalendar, dishes);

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
    /// a|  lunchAndDinnerDish2Servings|  dinnerDish                 |
    /// y|2.Person 2                   |2.Person 2                   |
    /// 2|  lunchAndDinnerDish3Servings|  lunchAndDinnerDish3Servings|
    /// -|------------Lunch------------|-----------Dinner------------|
    /// D|1.Person 1                   |1.Person 1                   |
    /// a|  lunchAndDinnerDish3Servings|  lunchAndDinnerDish2Servings|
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

        var sut = new DefaultMenuCalculationStrategy(Resources);
        var result = sut.Calculate(menuCalendar, dishes);
        int dishesServingsIndex = 0;
        var expectedServings = new[]
        {
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish2Servings,
            lunchAndDinnerDish2Servings,
            lunchAndDinnerDish3Servings,
            dinnerDish,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish3Servings,
            lunchAndDinnerDish2Servings,
            lunchAndDinnerDish2Servings,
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

        var sut = new DefaultMenuCalculationStrategy(Resources);
        var result = sut.Calculate(menuCalendar, dishes);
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
}
