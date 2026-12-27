using Microsoft.Extensions.Localization;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.Core.Common.Resources;

public class CommonTerms : ICommonTerms
{
    private readonly IStringLocalizer<CommonTerms> _localizer;

    public CommonTerms (IStringLocalizer<CommonTerms> localizer)
    {
        _localizer = localizer;
    }

    public string MeasureUnit => GetString(nameof(MeasureUnit));

    public string Product => GetString(nameof(Product));

    public string Dish => GetString(nameof(Dish));

    public string Menu => GetString(nameof(Menu));

    public string Person => GetString(nameof(Person));

    public string MealOfTheDayType => GetString(nameof(MealOfTheDayType));

    public string And => GetString(nameof(And));

    public string Dishes (int count) => count == 1 ? GetString("OneDish") : string.Format(GetString(nameof(Dishes)), count);

    public string Menus (int count) => count == 1 ? GetString("OneMenu") : string.Format(GetString(nameof(Menus)), count);

    public string DishState (DishState state)
    {
        return GetString(state.ToString());
    }

    public string DayOfWeek (DayOfWeek dayOfWeek)
    {
        return GetString(dayOfWeek.ToString());
    }

    private string GetString (string name) => _localizer[name]!;
}
