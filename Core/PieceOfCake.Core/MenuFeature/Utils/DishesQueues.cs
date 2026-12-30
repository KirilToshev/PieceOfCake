using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.MenuFeature.Utils;

public class DishesQueues
{
    private readonly IDictionary<MealOfTheDayType, Queue<Dish>> _dishesQueues;

    private DishesQueues (IDictionary<MealOfTheDayType, Queue<Dish>> dishesQueues)
    {
        _dishesQueues = dishesQueues;
    }

    public Queue<Dish> this[MealOfTheDayType mealOfTheDayType]
    {
        get => _dishesQueues[mealOfTheDayType];
    }

    public void MoveDishAtTheEndOfAllQueues(Dish dishToDequeue)
    {
        foreach (var currenDishesQueue in _dishesQueues.Values)
        {
            var dish = currenDishesQueue.Peek();
            if (dishToDequeue.Equals(dish))
            {
                currenDishesQueue.Dequeue();
                currenDishesQueue.Enqueue(dish);
            }
        }
    }

    public static Result<DishesQueues> Create(
        IEnumerable<Dish> dishes,
        IEnumerable<MealOfTheDayType> mealTypes,
        IResources resources)
    {
        var dishesQueues = dishes.SelectMany(x => x.MealOfTheDayTypes)
            .Distinct()
            .ToDictionary(key => key,
            value => new Queue<Dish>(dishes
                .Where(x => x.MealOfTheDayTypes
                .Select(mt => mt.Id)
                .Contains(value.Id))));

        var withoutDishes = mealTypes.Except(dishesQueues.Keys).ToList();
        if (withoutDishes.Count > 0)
        {
            return Result.Failure<DishesQueues>(resources.GenereteSentence(
                x => x.UserErrors.MealsWithoutDishes,
                x => string.Join(", ", withoutDishes.Select(mealType => mealType.Name.Value))));
        }

        return new DishesQueues(dishesQueues);
    }
}
