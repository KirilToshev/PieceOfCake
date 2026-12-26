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

    /// <param name="emails">The email addresses of <see cref="People"/>, to say who would lose their place.</param>
    public Result<Menu> Update (
        DateTime startDate,
        DateTime endDate,
        ushort numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IReadOnlyDictionary<Guid, string> emails,
        IResources resources)
    {
        var menuResult = Create(OwnerId, startDate, endDate, numberOfPeople, mealOfTheDayTypes, resources);
        if (menuResult.IsFailure)
            return menuResult;

        var withoutPlace = _people.Where(x => x.Place > numberOfPeople).OrderBy(x => x.Place)
            .Select(x => $"{emails[x.UserId]} ({x.Place})").ToList();
        if (withoutPlace.Count > 0)
            return Result.Failure<Menu>(resources.GenereteSentence(
                x => x.UserErrors.MenuPeopleWouldLosePlace, x => string.Join(", ", withoutPlace)));

        MealOfTheDayTypes = menuResult.Value.MealOfTheDayTypes;
        Duration = menuResult.Value.Duration;
        NumberOfPeople = numberOfPeople;
        ClearCalendar();

        return Result.Success(this);
    }

    /// <summary>
    /// Gives a free place to a user. Someone who already has another place in this menu moves.
    /// </summary>
    public Result<Menu> LinkPerson (ushort place, Guid userId, IResources resources)
    {
        if (place < 1 || place > NumberOfPeople)
            return Result.Failure<Menu>(resources.GenereteSentence(
                x => x.UserErrors.MenuPlaceNotFound, x => place.ToString(), x => NumberOfPeople.ToString()));

        var current = _people.Find(x => x.Place == place);
        if (current is not null)
            return current.UserId == userId
                ? this
                : Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuPlaceIsTaken, x => place.ToString()));

        _people.RemoveAll(x => x.UserId == userId);
        _people.Add(new MenuPerson(place, userId));
        return this;
    }

    public void UnlinkPerson (ushort place) => _people.RemoveAll(x => x.Place == place);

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
