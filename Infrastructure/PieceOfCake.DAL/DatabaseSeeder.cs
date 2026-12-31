using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.ValueObjects;

namespace PieceOfCake.DAL;

/// <summary>
/// Gives a new database some measure units, meal types and dishes to start with.
/// </summary>
/// <remarks>
/// EF Core runs this after every migration run, even if no migration was applied.
/// Users own this data afterwards, so it is only added to a database without any. Otherwise deleted dishes would come back.
/// </remarks>
internal static class DatabaseSeeder
{
    private sealed record IngredientData (string Product, float Quantity, string MeasureUnit);

    private sealed record DishData (string Name, string Description, byte ServingSize, string[] MealTypes, IngredientData[] Ingredients);

    private static readonly string[] _measureUnits = ["g", "kg", "ml", "l", "tsp", "tbsp", "pcs"];
    private static readonly string[] _mealOfTheDayTypes = ["Breakfast", "Lunch", "Dinner"];

    // The products are the ones used here.
    private static readonly DishData[] _dishes =
    [
        new("Oatmeal with banana", "Simmer the oats in the milk for 5 minutes. Top with sliced banana and honey.", 2, ["Breakfast"],
        [
            new("Rolled oats", 100, "g"),
            new("Milk", 400, "ml"),
            new("Bananas", 1, "pcs"),
            new("Honey", 1, "tbsp")
        ]),
        new("Scrambled eggs", "Beat the eggs with the salt. Stir them in the melted butter over low heat until just set.", 2, ["Breakfast"],
        [
            new("Eggs", 4, "pcs"),
            new("Butter", 15, "g"),
            new("Salt", 0.5f, "tsp")
        ]),
        new("Shopska salad", "Dice the vegetables, dress them with the oil and salt, and grate the cheese on top.", 2, ["Lunch", "Dinner"],
        [
            new("Tomatoes", 3, "pcs"),
            new("Cucumbers", 1, "pcs"),
            new("Onions", 1, "pcs"),
            new("White brined cheese", 100, "g"),
            new("Sunflower oil", 2, "tbsp"),
            new("Salt", 0.5f, "tsp")
        ]),
        new("Lentil soup", "Soften the chopped vegetables in the oil. Add the lentils and 1.5 l of water, and simmer for 30 minutes.", 4, ["Lunch", "Dinner"],
        [
            new("Lentils", 250, "g"),
            new("Carrots", 2, "pcs"),
            new("Onions", 1, "pcs"),
            new("Sunflower oil", 2, "tbsp"),
            new("Salt", 1, "tsp")
        ]),
        new("Chicken with rice", "Brown the diced chicken and onion in the oil. Add the rice and 500 ml of water, cover and cook for 20 minutes.", 4, ["Lunch", "Dinner"],
        [
            new("Chicken breast", 500, "g"),
            new("Rice", 200, "g"),
            new("Onions", 1, "pcs"),
            new("Sunflower oil", 2, "tbsp"),
            new("Salt", 1, "tsp")
        ]),
        new("Spaghetti with tomato sauce", "Cook the chopped tomatoes in the oil for 20 minutes. Season with the salt and toss with the boiled spaghetti.", 4, ["Dinner"],
        [
            new("Spaghetti", 400, "g"),
            new("Tomatoes", 6, "pcs"),
            new("Sunflower oil", 2, "tbsp"),
            new("Salt", 1, "tsp")
        ])
    ];

    public static async Task SeedAsync (DbContext context, IResources resources, CancellationToken cancellationToken)
    {
        if (await context.Set<MeasureUnit>().AnyAsync(cancellationToken)
            || await context.Set<MealOfTheDayType>().AnyAsync(cancellationToken)
            || await context.Set<Product>().AnyAsync(cancellationToken)
            || await context.Set<Dish>().AnyAsync(cancellationToken))
            return;

        // Not disposed, because the context belongs to the caller.
        IUnitOfWork unitOfWork = new UnitOfWork((PocDbContext)context);

        var measureUnits = new Dictionary<string, MeasureUnit>();
        foreach (var name in _measureUnits)
        {
            measureUnits[name] = (await MeasureUnit.CreateAsync(name, resources, unitOfWork, cancellationToken)).Value;
            unitOfWork.MeasureUnitRepository.Insert(measureUnits[name]);
        }

        var mealTypes = new Dictionary<string, MealOfTheDayType>();
        foreach (var name in _mealOfTheDayTypes)
        {
            mealTypes[name] = (await MealOfTheDayType.Create(name, resources, unitOfWork, cancellationToken)).Value;
            unitOfWork.MealOfTheDayTypeRepository.Insert(mealTypes[name]);
        }
        MealOfTheDayType.Arrange(_mealOfTheDayTypes.Select(x => mealTypes[x]));

        var products = new Dictionary<string, Product>();
        foreach (var name in _dishes.SelectMany(x => x.Ingredients).Select(x => x.Product).Distinct())
        {
            products[name] = (await Product.CreateAsync(ownerId: null, name, Visibility.Public, resources, unitOfWork, cancellationToken)).Value;
            unitOfWork.ProductRepository.Insert(products[name]);
        }

        foreach (var data in _dishes)
        {
            var ingredients = data.Ingredients
                .Select(x => Ingredient.Create(x.Quantity, measureUnits[x.MeasureUnit], products[x.Product], resources).Value)
                .ToList();
            var dish = Dish.Create(
                ownerId: null, data.Name, data.Description, data.ServingSize, data.MealTypes.Select(x => mealTypes[x]).ToList(), ingredients, resources).Value;
            // Ready to be used in menus, without a review.
            dish.SubmitForApproval(DateTimeOffset.UtcNow);
            await dish.ApproveAsync(reviewerId: null, DateTimeOffset.UtcNow, resources, unitOfWork, cancellationToken);
            unitOfWork.DishRepository.Insert(dish);
        }

        await unitOfWork.SaveAsync(cancellationToken);
    }
}
