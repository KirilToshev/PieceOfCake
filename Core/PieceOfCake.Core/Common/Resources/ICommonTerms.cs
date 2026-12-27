using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.Core.Common.Resources;

public interface ICommonTerms
{
    public string MeasureUnit { get; }
    public string Product { get; }
    public string Dish { get; }
    public string Menu { get; }
    public string Person { get; }
    public string MealOfTheDayType { get; }
    public string And { get; }

    /// <summary>
    /// Such as "1 dish" or "5 dishes".
    /// </summary>
    string Dishes (int count);

    /// <summary>
    /// Such as "1 menu" or "5 menus".
    /// </summary>
    string Menus (int count);

    string DishState (DishState state);
    string DayOfWeek (DayOfWeek dayOfWeek);
}
