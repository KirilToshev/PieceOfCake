using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.ValueObjects;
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
    private readonly List<MenuInvitation> _invitations = [];

    protected Menu ()
    {

    }

    private Menu (
        Guid? ownerId,
        Name? name,
        TimePeriod duration,
        ushort numberOfPeople,
        IEnumerable<MenuPerson> people,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        MenuType type = MenuType.None)
    {
        OwnerId = ownerId;
        Name = name;
        Duration = duration;
        NumberOfPeople = numberOfPeople;
        MealOfTheDayTypes = mealOfTheDayTypes.ToList();
        Type = type;
        Calendar = new List<CalendarItem> ();
        GivePlaces(people);
    }

    /// <summary>
    /// The user who created the menu. They only eat from it when they are one of the <see cref="People"/>.
    /// Menus from before there were accounts have no owner.
    /// </summary>
    public Guid? OwnerId { get; private set; }

    /// <summary>
    /// Optional, and doesn't have to be unique.
    /// </summary>
    public Name? Name { get; private set; }

    public ushort NumberOfPeople { get; private set; }

    /// <summary>
    /// Everyone who eats from this menu. Empty places are not in the list.
    /// </summary>
    public IReadOnlyCollection<MenuPerson> People => _people.AsReadOnly();

    /// <summary>
    /// At most one for each place, and never for the place of a user. Expired ones can still be in the list.
    /// </summary>
    public IReadOnlyCollection<MenuInvitation> Invitations => _invitations.AsReadOnly();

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

    /// <param name="people">Who eats from the menu, in the order of their places.</param>
    /// <param name="numberOfPeople">Higher than the number of <paramref name="people"/> to get free places. Without it, there are none.</param>
    public static Result<Menu> Create (
        Guid? ownerId,
        DateTime startDate,
        DateTime endDate,
        IReadOnlyCollection<MenuPerson> people,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IResources resources,
        string? name = null,
        ushort? numberOfPeople = null)
    {
        var duration = Validate(startDate, endDate, numberOfPeople ?? people.Count, mealOfTheDayTypes, resources);
        if (duration.IsFailure)
            return duration.ConvertFailure<Menu>();

        var menuName = CreateName(name, resources);
        if (menuName.IsFailure)
            return menuName.ConvertFailure<Menu>();

        if (people.Select(x => x.Identity).HasDuplicates())
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuPeopleMustBeUnique));

        var places = numberOfPeople ?? (ushort)people.Count;
        if (people.Count > places)
            return HasMorePeople(people.Count, places, resources);

        return Result.Success(new Menu(ownerId, menuName.Value, duration.Value, places, people, mealOfTheDayTypes));
    }

    private static Result<Menu> HasMorePeople (int people, int places, IResources resources) =>
        Result.Failure<Menu>(resources.GenereteSentence(
            x => x.UserErrors.MenuHasMorePeople, x => people.ToString(), x => (people - places).ToString()));

    private static Result<Name?> CreateName (string? name, IResources resources) =>
        string.IsNullOrWhiteSpace(name)
            ? Result.Success<Name?>(null)
            : Name.Create(name.Trim(), resources, x => x.CommonTerms.Menu, Constants.FIFTY).Map(x => (Name?)x);

    private static Result<TimePeriod> Validate (
        DateTime startDate,
        DateTime endDate,
        int numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IResources resources)
    {
        var duration = TimePeriod.Create(startDate, endDate, resources);
        if (duration.IsFailure)
            return duration;

        if (duration.Value.DaysDifference > MaxDays)
            return Result.Failure<TimePeriod>(resources.GenereteSentence(x => x.UserErrors.MenuExceedsMaxDays, x => MaxDays.ToString()));

        if (!mealOfTheDayTypes.Any())
            return Result.Failure<TimePeriod>(resources.GenereteSentence(x => x.UserErrors.MenuMustHaveAtLeastOneServing));

        if (mealOfTheDayTypes.HasDuplicates())
            return Result.Failure<TimePeriod>(resources.GenereteSentence(x => x.UserErrors.MealOfTheDayTypeAlreadyExists));

        if (numberOfPeople < 1)
            return Result.Failure<TimePeriod>(resources.GenereteSentence(x => x.UserErrors.MenuMustHaveAtleastOnePerson));

        if (numberOfPeople > MaxPeople)
            return Result.Failure<TimePeriod>(resources.GenereteSentence(x => x.UserErrors.MenuExceedsMaxPeople, x => MaxPeople.ToString()));

        return duration;
    }

    /// <summary>
    /// Replaces all of these values. The calendar is only emptied when it no longer fits, so not for a new name.
    /// </summary>
    public Result<Menu> Update (
        DateTime startDate,
        DateTime endDate,
        ushort numberOfPeople,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IResources resources,
        string? name = null)
    {
        var duration = Validate(startDate, endDate, numberOfPeople, mealOfTheDayTypes, resources);
        if (duration.IsFailure)
            return duration.ConvertFailure<Menu>();

        var menuName = CreateName(name, resources);
        if (menuName.IsFailure)
            return menuName.ConvertFailure<Menu>();

        if (_people.Count > numberOfPeople)
            return HasMorePeople(_people.Count, numberOfPeople, resources);

        Name = menuName.Value;

        var calendarStillFits = duration.Value == Duration
            && numberOfPeople == NumberOfPeople
            && mealOfTheDayTypes.Select(x => x.Id).ToHashSet().SetEquals(MealOfTheDayTypes.Select(x => x.Id));
        if (calendarStillFits)
            return Result.Success(this);

        MealOfTheDayTypes = mealOfTheDayTypes.ToList();
        Duration = duration.Value;
        NumberOfPeople = numberOfPeople;
        ClearCalendar();
        _invitations.RemoveAll(x => x.Place > numberOfPeople);

        // Without a calendar the places have no dishes yet, so it's safe to move people whose place is gone.
        var withoutPlace = _people.Where(x => x.Place > numberOfPeople).ToList();
        _people.RemoveAll(withoutPlace.Contains);
        GivePlaces(withoutPlace);

        return Result.Success(this);
    }

    /// <summary>
    /// Gives someone the first free place. A user who is already in the menu keeps theirs.
    /// </summary>
    public Result<Menu> AddPerson (MenuPerson person, IResources resources)
    {
        if (_people.Any(x => x.Identity == person.Identity))
            return person.Name is null
                ? this
                : Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuPeopleMustBeUnique));

        if (_people.Count >= NumberOfPeople)
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuHasNoFreePlace));

        GivePlaces([person]);
        return this;
    }

    /// <summary>
    /// Empties a place, and ends its invitation. The others keep theirs, because the calendar has a dish for each place.
    /// </summary>
    public void RemovePerson (ushort place)
    {
        _people.RemoveAll(x => x.Place == place);
        CancelInvitation(place);
    }

    /// <summary>
    /// Invites someone to a free place, or to the place of a name. This ends the previous invitation for that place.
    /// </summary>
    /// <returns>The code for <see cref="AcceptInvitation"/>. The menu only keeps a hash, so it can't be read again.</returns>
    public Result<string> Invite (ushort place, DateTimeOffset now, IResources resources)
    {
        if (place < 1 || place > NumberOfPeople)
            return Result.Failure<string>(resources.GenereteSentence(x => x.UserErrors.MenuPlaceNotFound, x => place.ToString()));

        if (_people.Any(x => x.Place == place && x.UserId is not null))
            return Result.Failure<string>(resources.GenereteSentence(x => x.UserErrors.MenuPlaceHasUser));

        CancelInvitation(place);
        var (invitation, code) = MenuInvitation.Create(place, now);
        _invitations.Add(invitation);
        return Result.Success(code);
    }

    public void CancelInvitation (ushort place) => _invitations.RemoveAll(x => x.Place == place);

    /// <summary>
    /// Empty when the code is wrong, or when the invitation was used, cancelled or has expired.
    /// </summary>
    public MenuInvitation? FindInvitation (string code, DateTimeOffset now)
    {
        var codeHash = MenuInvitation.Hash(code);
        return _invitations.FirstOrDefault(x => x.CodeHash == codeHash && x.IsOpen(now));
    }

    /// <summary>
    /// Gives the place of the invitation to a user, also when a name has it. The dishes of the place stay the same.
    /// </summary>
    public Result<Menu> AcceptInvitation (string code, Guid userId, DateTimeOffset now, IResources resources)
    {
        if (FindInvitation(code, now) is not { } invitation)
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.InvitationNotFound));

        // The invitation stays, because it is for someone else.
        if (_people.Any(x => x.UserId == userId))
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.AlreadyInMenu));

        RemovePerson(invitation.Place);
        _people.Add(MenuPerson.ForUser(userId) with { Place = invitation.Place });
        return this;
    }

    /// <summary>
    /// Free places with an invitation come last, because someone can still accept it. Whoever gets such a place ends the invitation.
    /// </summary>
    private void GivePlaces (IEnumerable<MenuPerson> people)
    {
        var freePlaces = Enumerable.Range(1, NumberOfPeople).Select(x => (ushort)x).Except(_people.Select(x => x.Place))
            .OrderBy(place => _invitations.Any(x => x.Place == place));
        var newPeople = freePlaces.Zip(people, (place, person) => person with { Place = place }).ToList();
        _people.AddRange(newPeople);
        _invitations.RemoveAll(x => newPeople.Any(person => person.Place == x.Place));
    }

    /// <summary>
    /// What a user eats on a date: the dish of their place in each meal.
    /// Empty when they are not in the menu, or when it has no calendar for that date.
    /// </summary>
    public IReadOnlyCollection<(MealOfTheDayType MealOfTheDayType, Dish Dish)> GetMeals (Guid userId, DateOnly date)
    {
        if (_people.FirstOrDefault(x => x.UserId == userId) is not { } person)
            return [];

        return MealOfTheDayTypes.InOrder()
            .Join(
                Calendar.Where(day => day.Date == date).SelectMany(day => day.MealOfTheDayTypes),
                type => type.Id,
                meal => meal.Id,
                (type, meal) => (type, _dishes.First(x => x.Id == meal.Dishes.ElementAt(person.Place - 1).Id)))
            .ToList();
    }

    /// <summary>
    /// Plans the whole menu again, and replaces the calendar that it has.
    /// </summary>
    public async Task<Result> GenerateCalendar(IDishRepository dishRepository, IResources resources, CancellationToken cancellationToken) =>
        Plan(NewCalendar(), new HashSet<Guid>(), await GetDishes(dishRepository, cancellationToken), resources)
            .Tap(Use);

    /// <summary>
    /// Proposes other dishes, and doesn't change the menu. So people can try until they like it, and then use <see cref="AcceptProposal"/>.
    /// </summary>
    /// <param name="shown">The proposal that people see now. When it is empty, they see the calendar that the menu has.</param>
    /// <param name="selectedDishes">These stay on that day. The others are replaced, first with what is left of the dishes that stay.</param>
    /// <param name="today">The date for the user. The days before it stay as they are.</param>
    public Task<Result<MenuProposal>> Shuffle (
        IReadOnlyCollection<CalendarItem> shown,
        IReadOnlySet<(DateOnly Date, Guid DishId)> selectedDishes,
        DateOnly today,
        IDishRepository dishRepository,
        IResources resources,
        CancellationToken cancellationToken) =>
        Replan(shown, (date, dishId) => selectedDishes.Contains((date, dishId)), false, today, dishRepository, resources, cancellationToken);

    /// <summary>
    /// Like <see cref="Shuffle"/>, but it only replaces this dish on this day, in all its meals there.
    /// What is left of other dishes isn't planned first. Otherwise leftovers would come back each time.
    /// </summary>
    public Task<Result<MenuProposal>> ShuffleDish (
        IReadOnlyCollection<CalendarItem> shown,
        DateOnly date,
        Guid dishId,
        DateOnly today,
        IDishRepository dishRepository,
        IResources resources,
        CancellationToken cancellationToken) =>
        Replan(shown, (day, id) => day != date || id != dishId, true, today, dishRepository, resources, cancellationToken);

    /// <param name="stays">Whether a dish stays on a day.</param>
    /// <param name="isOneDish">All places that become empty get the same dish.</param>
    private async Task<Result<MenuProposal>> Replan (
        IReadOnlyCollection<CalendarItem> shown,
        Func<DateOnly, Guid, bool> stays,
        bool isOneDish,
        DateOnly today,
        IDishRepository dishRepository,
        IResources resources,
        CancellationToken cancellationToken)
    {
        var days = shown.Count > 0 ? AddEarlierDays(shown, today, resources) : Result.Success(Calendar.ToList());
        if (days.IsFailure)
            return days.ConvertFailure<MenuProposal>();
        if (isOneDish && days.Value.Count == 0)
            return Result.Failure<MenuProposal>(resources.GenereteSentence(x => x.UserErrors.MenuHasChanged));

        var dishes = await GetDishes(dishRepository, cancellationToken);
        // The menu keeps its own dishes, also when it could no longer be planned with them.
        var known = dishes.UnionBy(_dishes, dish => dish.Id).ToDictionary(dish => dish.Id);
        var hasCalendar = Calendar.Any();
        var calendar = NewCalendar();
        var refusedDishes = new HashSet<Guid>();
        foreach (var day in days.Value)
            foreach (var meal in day.MealOfTheDayTypes)
                foreach (var (personIndex, dish) in meal.Dishes.Index())
                    if ((hasCalendar && day.Date < today) || stays(day.Date, dish.Id))
                        // Nothing when the dish is no longer available, so it gets replaced.
                        calendar[day.Date, meal.Id, personIndex] = known.GetValueOrDefault(dish.Id);
                    else
                        refusedDishes.Add(dish.Id);

        return Plan(calendar, refusedDishes, dishes, resources, isOneDish);
    }

    /// <summary>
    /// Gives the menu a calendar that people chose, usually with <see cref="Shuffle"/>.
    /// It can only have dishes that the menu has already or could be planned with. Otherwise people could open private dishes of others this way.
    /// </summary>
    /// <param name="today">The date for the user. The days before it stay as they are.</param>
    public async Task<Result<Menu>> AcceptProposal (
        IReadOnlyCollection<CalendarItem> proposal,
        DateOnly today,
        IDishRepository dishRepository,
        IResources resources,
        CancellationToken cancellationToken)
    {
        var days = AddEarlierDays(proposal, today, resources);
        if (days.IsFailure)
            return days.ConvertFailure<Menu>();

        var ids = GetDishIds(days.Value);
        var allowed = await dishRepository.GetAsync(new ByIdsSpecification<Dish>(ids).And(MayBePlanned()), cancellationToken);
        var dishes = allowed.UnionBy(_dishes.Where(dish => ids.Contains(dish.Id)), dish => dish.Id).ToList();
        if (dishes.Count < ids.Count)
            return Result.Failure<Menu>(resources.GenereteSentence(x => x.UserErrors.MenuDishesNotAvailable));

        Use(new MenuProposal(days.Value, dishes));
        return this;
    }

    /// <summary>
    /// The public dishes and the private ones of the owner, also when an administrator plans the menu.
    /// </summary>
    private Specification<Dish> MayBePlanned ()
    {
        var isPublic = new DishIsPublicSpecification();
        return OwnerId is { } ownerId ? isPublic.Or(new DishOwnedBySpecification(ownerId)) : isPublic;
    }

    private Task<IReadOnlyCollection<Dish>> GetDishes (IDishRepository dishRepository, CancellationToken cancellationToken) =>
        dishRepository.GetAsync(
            new DishForMealOfTheDayTypesSpecification(MealOfTheDayTypes.Select(mt => mt.Id)).And(MayBePlanned()),
            cancellationToken);

    /// <summary>
    /// In the order of the day, so what is left of lunch is for dinner and not the other way around.
    /// </summary>
    private MenuCalendar NewCalendar () => new(Duration, NumberOfPeople, MealOfTheDayTypes.InOrder());

    private Result<MenuProposal> Plan (
        MenuCalendar calendar, IReadOnlySet<Guid> refusedDishes, IReadOnlyCollection<Dish> dishes, IResources resources, bool isOneDish = false)
    {
        var keptDishes = calendar.Dishes;
        var strategy = MenuCalculationFactory.GetStrategy(Type, resources);
        return (isOneDish ? strategy.Replace(calendar, dishes, refusedDishes) : strategy.Calculate(calendar, dishes, refusedDishes))
            .Map(days =>
            {
                var ids = GetDishIds(days);
                return new MenuProposal(days, dishes.UnionBy(keptDishes, dish => dish.Id).Where(dish => ids.Contains(dish.Id)).ToList());
            });
    }

    /// <summary>
    /// Takes the days before today from the calendar that the menu has, and the others from a proposal.
    /// A menu without a calendar has nothing to keep, so there a proposal can also be for days that are over.
    /// </summary>
    private Result<List<CalendarItem>> AddEarlierDays (IEnumerable<CalendarItem> proposal, DateOnly today, IResources resources)
    {
        var days = Calendar.Where(day => day.Date < today).UnionBy(proposal, day => day.Date).OrderBy(day => day.Date).ToList();

        var mealTypeIds = MealOfTheDayTypes.Select(x => x.Id).Order().ToList();
        var fits = days.Select(day => day.Date).SequenceEqual(Duration)
            && days.All(day => day.MealOfTheDayTypes.Select(meal => meal.Id).Order().SequenceEqual(mealTypeIds)
                && day.MealOfTheDayTypes.All(meal => meal.Dishes.Count() == NumberOfPeople));
        return fits
            ? days
            : Result.Failure<List<CalendarItem>>(resources.GenereteSentence(x => x.UserErrors.MenuHasChanged));
    }

    private static HashSet<Guid> GetDishIds (IEnumerable<CalendarItem> days) =>
        days.SelectMany(day => day.MealOfTheDayTypes).SelectMany(meal => meal.Dishes).Select(dish => dish.Id).ToHashSet();

    private void Use (MenuProposal proposal)
    {
        Calendar = proposal.Calendar;
        _dishes = proposal.Dishes.ToList();
    }

    public void ClearCalendar()
    {
        Calendar = [];
        _dishes = [];
    }
}
