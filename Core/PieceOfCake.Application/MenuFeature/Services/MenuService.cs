using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Dtos.Mapping;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Dtos.Mapping;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.Specifications;
using PieceOfCake.Core.MenuFeature.ValueObjects;

namespace PieceOfCake.Application.MenuFeature.Services;

public class MenuService : BaseService<IMenuRepository, Menu>, IMenuService
{
    private readonly ICurrentUser _currentUser;

    protected override IMenuRepository Repository => UnitOfWork.MenuRepository;

    public MenuService (
        IResources resources,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
        : base(resources, unitOfWork)
    {
        _currentUser = currentUser;
    }

    /// <summary>
    /// Menus are private. Others get the same answer as for a menu that doesn't exist.
    /// </summary>
    protected override async Task<Result<Menu>> GetEntityAsync (Guid id, CancellationToken cancellationToken) =>
        await base.GetEntityAsync(id, cancellationToken)
            .Bind(menu => _currentUser.CanChange(menu) || menu.People.Any(x => x.UserId == _currentUser.Id)
                ? menu
                : NotFound(id));

    /// <summary>
    /// The people linked to a menu can see it, but not change it.
    /// </summary>
    private Result<Menu> CheckOwner (Menu menu) =>
        _currentUser.CanChange(menu)
            ? menu
            : Result.Failure<Menu>(I18N.GenereteSentence(x => x.UserErrors.OnlyOwnerCanChange, x => x.CommonTerms.Menu));

    /// <summary>
    /// The user's own menus and the ones they eat from. Administrators get the same, so their own don't get lost.
    /// </summary>
    public async Task<IReadOnlyCollection<MenuGetDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var menus = await Repository.GetAsync(
            new MenuOwnedBySpecification(_currentUser.Id).Or(new MenuWithPersonSpecification(_currentUser.Id)),
            cancellationToken);
        var data = await GetMenuAdditionalData(cancellationToken, menus.ToArray());
        var names = await GetNames(cancellationToken, menus.ToArray());
        return menus.Select(x => MapToGetDto(x, data.mealTypes, data.dishes, names))
            .ToArray()
            .AsReadOnly();
    }

    public async Task<Result<MenuGetDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken);
        if(menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();
        return await LoadGetDto(menuResult.Value, cancellationToken);
    }

    public async Task<Result<MenuGetDto>> CreateAsync(MenuCreateDto createDto, CancellationToken cancellationToken)
    {
        var mealTypesResult = await GetRelatedMealOfTheDayTypes(createDto.MealOfTheDayTypes, cancellationToken);
        if (mealTypesResult.IsFailure)
            return mealTypesResult.ConvertFailure<MenuGetDto>();
        var mealTypes = mealTypesResult.Value;
        // An empty entry in the list has neither a user nor a name.
        var peopleResult = createDto.People.Select(x => MenuPerson.Create(x?.UserId, x?.Name, I18N)).Combine(" ");
        if (peopleResult.IsFailure)
            return peopleResult.ConvertFailure<MenuGetDto>();

        var menuResult = Menu.Create(
            ownerId: _currentUser.Id,
            startDate: createDto.StartDate,
            endDate: createDto.EndDate,
            people: peopleResult.Value.ToList(),
            mealOfTheDayTypes: mealTypes,
            I18N,
            name: createDto.Name,
            numberOfPeople: createDto.NumberOfPeople);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();
        var menu = menuResult.Value;

        var names = await GetNames(cancellationToken, menu);
        var unknownIds = menu.People.Select(x => x.UserId).OfType<Guid>().Except(names.Keys).ToList();
        if (unknownIds.Count > 0)
            return Result.Failure<MenuGetDto>(I18N.GenereteSentence(x => x.UserErrors.UsersNotFound, x => string.Join(", ", unknownIds)));

        Repository.Insert(menu);
        await UnitOfWork.SaveAsync(cancellationToken);
        return MapToGetDto(menu, mealTypes, Enumerable.Empty<Dish>(), names);
    }

    public async Task<Result<MenuGetDto>> UpdateAsync (MenuUpdateDto updateDto, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(updateDto.Id, cancellationToken).Bind(CheckOwner);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();
        var menu = menuResult.Value;
        var mealTypesResult = await GetRelatedMealOfTheDayTypes(updateDto.MealOfTheDayTypes, cancellationToken);
        if (mealTypesResult.IsFailure)
            return mealTypesResult.ConvertFailure<MenuGetDto>();
        var mealTypes = mealTypesResult.Value;

        return await menu.Update(
            startDate: updateDto.StartDate, 
            endDate: updateDto.EndDate, 
            numberOfPeople: updateDto.NumberOfPeople, 
            mealOfTheDayTypes: mealTypes,
            I18N,
            name: updateDto.Name)
            .Map(async updatedMenu =>
            {
                Repository.Update(updatedMenu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return MapToGetDto(
                    updatedMenu,
                    mealTypes,
                    updatedMenu.Dishes,
                    await GetNames(cancellationToken, updatedMenu));
            });
    }

    public async Task<Result> DeleteAsync (Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(CheckOwner)
            .Tap(async menu =>
            {
                Repository.Delete(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
            });
    }

    public async Task<Result<MenuGetDto>> GenerateDishesListAsync (Guid id, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken).Bind(CheckOwner);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();
        var menu = menuResult.Value;

        var result = await menu.GenerateCalendar(UnitOfWork.DishRepository, I18N, cancellationToken);
        if (result.IsFailure)
            return result.ConvertFailure<MenuGetDto>();

        Repository.Update(menu);
        await UnitOfWork.SaveAsync(cancellationToken);

        return MapToGetDto(menu, menu.MealOfTheDayTypes, menu.Dishes, await GetNames(cancellationToken, menu));
    }

    /// <summary>
    /// Proposes other dishes. Saves nothing, so the other people in the menu don't see every attempt.
    /// </summary>
    public async Task<Result<CalendarItemDto[]>> ShuffleCalendarAsync (Guid id, CalendarShuffleDto dto, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken).Bind(CheckOwner);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<CalendarItemDto[]>();
        var menu = menuResult.Value;

        var shown = dto.Days.MapToCalendar();
        var selectedDishes = dto.SelectedDishes.OfType<DishOnDayDto>().Select(x => (x.Date, x.DishId)).ToHashSet();
        var proposed = dto.OnlyDish is { } dish
            ? menu.ShuffleDish(shown, dish.Date, dish.DishId, dto.Today, UnitOfWork.DishRepository, I18N, cancellationToken)
            : menu.Shuffle(shown, selectedDishes, dto.Today, UnitOfWork.DishRepository, I18N, cancellationToken);
        return await proposed
            .Map(proposal => proposal.Calendar.Select(day => day.MapToDto(menu.MealOfTheDayTypes, proposal.Dishes)).ToArray());
    }

    /// <summary>
    /// Saves the calendar that the owner chose.
    /// </summary>
    public async Task<Result<MenuGetDto>> UpdateCalendarAsync (Guid id, CalendarUpdateDto dto, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(CheckOwner)
            .Bind(menu => menu.AcceptProposal(dto.Days.MapToCalendar(), dto.Today, UnitOfWork.DishRepository, I18N, cancellationToken))
            .Map(async menu =>
            {
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return MapToGetDto(menu, menu.MealOfTheDayTypes, menu.Dishes, await GetNames(cancellationToken, menu));
            });
    }

    /// <summary>
    /// Adds a user by their exact email address, or someone without an account by name, when the menu has a free place.
    /// </summary>
    public async Task<Result<MenuGetDto>> AddPersonAsync (Guid id, MenuPersonAddDto dto, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken).Bind(CheckOwner);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();

        var userId = dto.Email is null ? null : await UnitOfWork.UserRepository.FindIdByEmailAsync(dto.Email, cancellationToken);
        if (dto.Email is not null && userId is null)
            return Result.Failure<MenuGetDto>(I18N.GenereteSentence(x => x.UserErrors.EmailNotFound, x => dto.Email));

        return await MenuPerson.Create(userId, dto.Name, I18N)
            .Bind(person => menuResult.Value.AddPerson(person, I18N))
            .Map(async menu =>
            {
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return await LoadGetDto(menu, cancellationToken);
            });
    }

    /// <summary>
    /// Empties a place. Linked users can't change the menu, but they can always leave it.
    /// </summary>
    public async Task<Result> RemovePersonAsync (Guid id, ushort place, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(menu => menu.People.Any(x => x.Place == place && x.UserId == _currentUser.Id) ? menu : CheckOwner(menu))
            .Tap(async menu =>
            {
                menu.RemovePerson(place);
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
            });
    }

    /// <summary>
    /// Makes a link for a free place or the place of a name. The previous link for that place stops working.
    /// </summary>
    public async Task<Result<MenuInvitationCreatedDto>> InviteAsync (Guid id, ushort place, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken).Bind(CheckOwner);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuInvitationCreatedDto>();
        var menu = menuResult.Value;

        return await menu.Invite(place, DateTimeOffset.UtcNow, I18N)
            .Map(async code =>
            {
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return new MenuInvitationCreatedDto(code, menu.Invitations.Single(x => x.Place == place).ExpiresAt);
            });
    }

    public async Task<Result> CancelInvitationAsync (Guid id, ushort place, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(CheckOwner)
            .Tap(async menu =>
            {
                menu.CancelInvitation(place);
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
            });
    }

    /// <summary>
    /// What the user eats on a date, for each menu they are in. Administrators also only get their own meals.
    /// </summary>
    public async Task<IReadOnlyCollection<MenuMealsGetDto>> GetMyMealsAsync (DateOnly date, CancellationToken cancellationToken)
    {
        var menus = await Repository.GetAsync(
            new MenuWithPersonSpecification(_currentUser.Id).And(new MenuOnDateSpecification(date)),
            cancellationToken);
        var ownerNames = await UnitOfWork.UserRepository.GetNamesAsync(
            menus.Select(menu => menu.OwnerId).OfType<Guid>().Distinct(), cancellationToken);

        return menus
            .Select(menu => new MenuMealsGetDto
            {
                Menu = menu.MapToTitleDto(GetOwner(menu, ownerNames)),
                Meals = menu.GetMeals(_currentUser.Id, date).Select(meal => new MealGetDto
                {
                    MealOfTheDayType = meal.MealOfTheDayType.MapToGetDto(),
                    Dish = new DishInCalenderDto { Id = meal.Dish.Id, Name = meal.Dish.Name }
                }).ToArray()
            })
            .Where(x => x.Meals.Any())
            .ToArray()
            .AsReadOnly();
    }

    private async Task<MenuGetDto> LoadGetDto (Menu menu, CancellationToken cancellationToken)
    {
        var data = await GetMenuAdditionalData(cancellationToken, menu);
        return MapToGetDto(menu, data.mealTypes, data.dishes, await GetNames(cancellationToken, menu));
    }

    private MenuGetDto MapToGetDto (
        Menu menu,
        IEnumerable<MealOfTheDayType> mealTypes,
        IEnumerable<Dish> dishes,
        IReadOnlyDictionary<Guid, string> names)
    {
        var people = menu.People
            .OrderBy(x => x.Place)
            .Select(x => new MenuPersonGetDto(x.Place, x.UserId, x.UserId is { } userId ? names[userId] : x.Name!.Value))
            .ToArray();

        var canChange = _currentUser.CanChange(menu);
        var now = DateTimeOffset.UtcNow;
        var invitations = menu.Invitations
            .Where(x => canChange && x.IsOpen(now))
            .OrderBy(x => x.Place)
            .Select(x => new MenuInvitationGetDto(x.Place, x.ExpiresAt))
            .ToArray();

        return menu.MapToGetDto(mealTypes, dishes, people, invitations, GetOwner(menu, names), canChange);
    }

    private static UserNameDto? GetOwner (Menu menu, IReadOnlyDictionary<Guid, string> names) =>
        menu.OwnerId is { } ownerId ? new UserNameDto(ownerId, names[ownerId]) : null;

    /// <summary>
    /// The names of the owners and of the users who eat from these menus.
    /// </summary>
    private Task<IReadOnlyDictionary<Guid, string>> GetNames (CancellationToken cancellationToken, params Menu[] menus) =>
        UnitOfWork.UserRepository.GetNamesAsync(
            menus.SelectMany(menu => menu.People.Select(person => person.UserId).Append(menu.OwnerId)).OfType<Guid>().Distinct(),
            cancellationToken);

    private async Task<Result<IReadOnlyCollection<MealOfTheDayType>>> GetRelatedMealOfTheDayTypes(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var mealTypes = await UnitOfWork.MealOfTheDayTypeRepository
            .GetAsync(new ByIdsSpecification<MealOfTheDayType>(ids), cancellationToken);

        var unknownIds = ids.Except(mealTypes.Select(x => x.Id)).ToList();
        if (unknownIds.Count > 0)
            return Result.Failure<IReadOnlyCollection<MealOfTheDayType>>(
                I18N.GenereteSentence(x => x.UserErrors.IdNotFound, x => string.Join("; ", unknownIds)));

        return Result.Success(mealTypes);
    }

    private async Task<(
        IReadOnlyCollection<MealOfTheDayType> mealTypes
        , IReadOnlyCollection<Dish> dishes)> GetMenuAdditionalData(CancellationToken cancellationToken, params Menu[] menus)
    {
        // Why this can NOT be in parallel: https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/#aasync Tasking-dbcontext-threading-issues

        var allMealTypes = menus
            .SelectMany(m => m.Calendar.SelectMany(c => c.MealOfTheDayTypes));
        var dishIds = allMealTypes
            .SelectMany(mt => mt.Dishes.Select(dish => dish.Id));
        var mealTypes = await UnitOfWork.MealOfTheDayTypeRepository
            .GetAsync(new ByIdsSpecification<MealOfTheDayType>(allMealTypes.Select(mt => mt.Id)), cancellationToken);
        var dishes = await UnitOfWork.DishRepository
            .GetAsync(new ByIdsSpecification<Dish>(dishIds), cancellationToken);
        return (mealTypes, dishes);
    }
}
