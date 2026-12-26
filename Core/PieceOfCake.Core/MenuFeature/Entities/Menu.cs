using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.MenuFeature.Calendar;
using PieceOfCake.Core.MenuFeature.Enumerations;
using PieceOfCake.Core.MenuFeature.Factories;
using PieceOfCake.Core.MenuFeature.ValueObjects;

namespace PieceOfCake.Core.MenuFeature.Entities;

public class Menu : GuidEntity, IOwned
{
    public const int MaxDays = 31;
    public const ushort MaxPeople = 20;

    private List<Dish> _dishes = [];
    private readonly List<MenuPerson> _people = [];

    protected Menu ()
    {

    }

    private Menu (
        Guid? ownerId,
        TimePeriod duration,
        ushort numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        MenuType type = MenuType.None)
    {
        OwnerId = ownerId;
        Duration = duration;
        NumberOfPeople = numberOfPeople;
        MealOfTheDayTypes = mealOfTheDayTypes.ToList();
        Type = type;
        Calendar = new List<CalendarItem> ();
        if (ownerId is { } userId)
            _people.Add(new MenuPerson(1, userId));
    }

    /// <summary>
    /// The user who created the menu. Menus from before there were accounts have no owner.
    /// </summary>
    public Guid? OwnerId { get; private set; }

    public ushort NumberOfPeople { get; private set; }

    /// <summary>
    /// The users who eat from this menu. Places without a user are not in the list.
    /// </summary>
    public IReadOnlyCollection<MenuPerson> People => _people.AsReadOnly();

    public TimePeriod Duration { get; private set; }
    public MenuType Type { get; private set; }
    public IEnumerable<MealOfTheDayType> MealOfTheDayTypes { get; private set; }
    public IEnumerable<CalendarItem> Calendar { get; private set; }

    //TODO: MenuSummary Feature
    //public MenuSummary GetSummary(){}
    //Move TotalServingsCount and TotalDishesCounter into MenuSummary object 
    public int TotalServingsCount => Duration.DaysDifference * MealOfTheDayTypes.Count() * NumberOfPeople;
    public IDictionary<Guid, int>? TotalDishesCounter =>
        Calendar?.Select(c => c.MealOfTheDayTypes.ToList())
            .Aggregate((curr, next) => { curr.AddRange(next); return curr; })
            .Select(x => x.Dishes.ToList())
            .Aggregate((curr, next) => { curr.AddRange(next); return curr; })
            .GroupBy(kvPair => kvPair.Id)
            .ToDictionary(x => x.Key, x => x.Count());

    public virtual IReadOnlyCollection<Dish> Dishes => _dishes.ToList().AsReadOnly();

    public static Result<Menu> Create (
        Guid? ownerId,
        DateTime startDate,
        DateTime endDate,
        ushort numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IResources resources)
    {
        var duration = TimePeriod.Create(startDate, endDate, resources);
        if (duration.IsFailure)
            return duration.ConvertFailure<Menu>();

        if (duration.Value.DaysDifference > MaxDays)
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuExceedsMaxDays, x => MaxDays.ToString()));

        if (!mealOfTheDayTypes.Any())
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuMustHaveAtLeastOneServing));

        if (mealOfTheDayTypes.HasDuplicates())
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MealOfTheDayTypeAlreadyExists));

        if (numberOfPeople < 1)
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuMustHaveAtleastOnePerson));

        if (numberOfPeople > MaxPeople)
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuExceedsMaxPeople, x => MaxPeople.ToString()));

        return Result.Success(new Menu(ownerId, duration.Value, numberOfPeople, mealOfTheDayTypes));
    }

    public Result<Menu> Update (
        DateTime startDate,
        DateTime endDate,
        ushort numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IResources resources)
    {
        var menuResult = Create(OwnerId, startDate, endDate, numberOfPeople, mealOfTheDayTypes, resources);
        if (menuResult.IsFailure)
            return menuResult;

        if (_people.Count > numberOfPeople)
            return Result.Failure<Menu>(resources.GenereteSentence(
                x => x.UserErrors.MenuHasMoreLinkedPeople,
                x => _people.Count.ToString(), x => (_people.Count - numberOfPeople).ToString()));

        MealOfTheDayTypes = menuResult.Value.MealOfTheDayTypes;
        Duration = menuResult.Value.Duration;
        NumberOfPeople = numberOfPeople;
        ClearCalendar();

        // Without a calendar the places have no dishes yet, so it's safe to move people whose place is gone.
        var withoutPlace = _people.Where(x => x.Place > numberOfPeople).ToList();
        _people.RemoveAll(withoutPlace.Contains);
        GivePlaces(withoutPlace.Select(x => x.UserId));

        return Result.Success(this);
    }

    /// <summary>
    /// Gives each user the first free place. Those who are already linked keep theirs.
    /// </summary>
    public Result<Menu> LinkPeople (IEnumerable<Guid> userIds, IResources resources)
    {
        var newUserIds = userIds.Except(_people.Select(x => x.UserId)).ToList();
        var freePlaces = NumberOfPeople - _people.Count;
        if (newUserIds.Count > freePlaces)
            return Result.Failure<Menu>(resources.GenereteSentence(
                x => x.UserErrors.MenuHasNotEnoughPlaces, x => NumberOfPeople.ToString(), x => freePlaces.ToString()));

        GivePlaces(newUserIds);
        return this;
    }

    /// <summary>
    /// Empties the places of these users. The others keep theirs, because the calendar has a dish for each place.
    /// </summary>
    public void UnlinkPeople (IEnumerable<Guid> userIds) => _people.RemoveAll(x => userIds.Contains(x.UserId));

    private void GivePlaces (IEnumerable<Guid> userIds)
    {
        var freePlaces = Enumerable.Range(1, NumberOfPeople).Select(x => (ushort)x).Except(_people.Select(x => x.Place));
        _people.AddRange(freePlaces.Zip(userIds, (place, userId) => new MenuPerson(place, userId)).ToList());
    }

    public async Task<Result> GenerateCalendar(IDishRepository dishRepository, IResources resources, CancellationToken cancellationToken)
    {
        var dishes = await dishRepository.GetAsync(
            new DishForMealOfTheDayTypesSpecification(MealOfTheDayTypes.Select(mt => mt.Id)),
            cancellationToken);

        var calendar = new MenuCalendar(Duration, NumberOfPeople, MealOfTheDayTypes);
        var calculationStrategy = MenuCalculationFactory.GetStrategy(Type, resources);
        var result = calculationStrategy.Calculate(calendar, dishes);

        if (result.IsFailure)
            return result;

        Calendar = result.Value;

        var dishesIds = Calendar.SelectMany(ci => ci.MealOfTheDayTypes.SelectMany(mt => mt.Dishes))
                                .Select(dish => dish.Id).ToHashSet();

        _dishes = dishes.Where(dish => dishesIds.Contains(dish.Id)).ToList();

        return result;
    }

    public void ClearCalendar()
    {
        Calendar = [];
        _dishes = [];
    }
}
