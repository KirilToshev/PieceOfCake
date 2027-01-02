using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;

namespace PieceOfCake.Core.MenuFeature.Calendar;

/// <summary>
/// The calendar of a menu while it is planned: a dish for each day, meal and person, or nothing yet.
/// </summary>
public class MenuCalendar
{
    private readonly TimePeriod _duration;
    private readonly Dictionary<(DateOnly Date, Guid MealOfTheDayTypeId), Dish?[]> _meals = [];

    /// <param name="mealOfTheDayTypes">In the order of the day, because they are planned in it.</param>
    public MenuCalendar (
        TimePeriod duration,
        ushort numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes)
    {
        _duration = duration;
        NumberOfPeople = numberOfPeople;
        MealOfTheDayTypes = mealOfTheDayTypes.ToList();
        foreach (var date in duration)
            foreach (var mealType in MealOfTheDayTypes)
                _meals.Add((date, mealType.Id), new Dish?[numberOfPeople]);
    }

    public ushort NumberOfPeople { get; }

    public IReadOnlyList<MealOfTheDayType> MealOfTheDayTypes { get; }

    public Dish? this[DateOnly date, Guid mealOfTheDayTypeId, int personIndex]
    {
        get => _meals[(date, mealOfTheDayTypeId)][personIndex];
        set => _meals[(date, mealOfTheDayTypeId)][personIndex] = value;
    }

    /// <summary>
    /// The dishes it has already, each of them once.
    /// </summary>
    public IReadOnlySet<Dish> Dishes => _meals.Values.SelectMany(x => x).OfType<Dish>().ToHashSet();

    /// <summary>
    /// All places in the order in which people eat, with the dish that each of them has already.
    /// </summary>
    public IReadOnlyList<(DateOnly Date, MealOfTheDayType MealOfTheDayType, int PersonIndex, Dish? Dish)> Places =>
    [
        .. from date in _duration
           from mealType in MealOfTheDayTypes
           from personIndex in Enumerable.Range(0, NumberOfPeople)
           select (date, mealType, personIndex, this[date, mealType.Id, personIndex])
    ];

    /// <summary>
    /// What a menu stores. Only for a calendar without empty places.
    /// </summary>
    public IReadOnlyCollection<CalendarItem> Calendar =>
        _duration.Select(date => new CalendarItem
        {
            Date = date,
            MealOfTheDayTypes = MealOfTheDayTypes.Select(mealType => new MealOfTheDayTypeInCalendar
            {
                Id = mealType.Id,
                Dishes = _meals[(date, mealType.Id)].Select(dish => new DishInCalendar { Id = dish!.Id }).ToList()
            }).ToList()
        }).ToList();
}
