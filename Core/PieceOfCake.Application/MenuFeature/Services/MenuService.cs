using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Dtos.Mapping;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.Specifications;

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

    public async Task<IReadOnlyCollection<MenuGetDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var menus = _currentUser.IsAdmin
            ? await Repository.GetAsync(cancellationToken)
            : await Repository.GetAsync(
                new MenuOwnedBySpecification(_currentUser.Id).Or(new MenuWithPersonSpecification(_currentUser.Id)),
                cancellationToken);
        var data = await GetMenuAdditionalData(cancellationToken, menus.ToArray());
        var emails = await GetEmails(cancellationToken, menus.ToArray());
        return menus.Select(x => MapToGetDto(x, data.mealTypes, data.dishes, emails))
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
        return await Menu.Create(
            ownerId: _currentUser.Id,
            startDate: createDto.StartDate,
            endDate: createDto.EndDate,
            numberOfPeople: createDto.NumberOfPeople, 
            mealOfTheDayTypes: mealTypes,
            I18N)
            .Map(async menu =>
            {
                Repository.Insert(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return MapToGetDto(
                    menu,
                    mealTypes,
                    Enumerable.Empty<Dish>(),
                    await GetEmails(cancellationToken, menu));
            });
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
            I18N)
            .Map(async updatedMenu =>
            {
                Repository.Update(updatedMenu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return MapToGetDto(
                    updatedMenu,
                    mealTypes,
                    Enumerable.Empty<Dish>(),
                    await GetEmails(cancellationToken, updatedMenu));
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

        return MapToGetDto(menu, menu.MealOfTheDayTypes, menu.Dishes, await GetEmails(cancellationToken, menu));
    }

    /// <summary>
    /// Links people by their exact email address. Either all of them, or nobody when one is unknown or doesn't fit.
    /// </summary>
    public async Task<Result<MenuGetDto>> LinkPeopleAsync (Guid id, MenuPeopleDto dto, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken).Bind(CheckOwner);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();

        // Also stops someone from checking a long list of addresses for accounts.
        if (dto.Emails.Count > Menu.MaxPeople)
            return Result.Failure<MenuGetDto>(I18N.GenereteSentence(x => x.UserErrors.MenuExceedsMaxPeople, x => Menu.MaxPeople.ToString()));

        var userIds = await UnitOfWork.UserRepository.FindIdsAsync(dto.Emails, cancellationToken);
        var unknownEmails = dto.Emails.Except(userIds.Keys).ToList();
        if (unknownEmails.Count > 0)
            return Result.Failure<MenuGetDto>(I18N.GenereteSentence(x => x.UserErrors.EmailNotFound, x => string.Join(", ", unknownEmails)));

        return await menuResult.Value.LinkPeople(userIds.Values, I18N)
            .Map(async menu =>
            {
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return await LoadGetDto(menu, cancellationToken);
            });
    }

    /// <summary>
    /// Unlinks people, and ignores addresses that aren't linked. Linked people can only unlink themselves.
    /// </summary>
    public async Task<Result> UnlinkPeopleAsync (Guid id, MenuPeopleDto dto, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken);
        if (menuResult.IsFailure)
            return menuResult;

        var emails = await GetEmails(cancellationToken, menuResult.Value);
        var userIds = emails.Where(x => dto.Emails.Contains(x.Value, StringComparer.OrdinalIgnoreCase)).Select(x => x.Key).ToList();
        var onlyMyself = userIds.Count == 1 && userIds[0] == _currentUser.Id;

        return await (onlyMyself ? menuResult : CheckOwner(menuResult.Value))
            .Tap(async menu =>
            {
                menu.UnlinkPeople(userIds);
                Repository.Update(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
            });
    }

    private async Task<MenuGetDto> LoadGetDto (Menu menu, CancellationToken cancellationToken)
    {
        var data = await GetMenuAdditionalData(cancellationToken, menu);
        return MapToGetDto(menu, data.mealTypes, data.dishes, await GetEmails(cancellationToken, menu));
    }

    private MenuGetDto MapToGetDto (
        Menu menu,
        IEnumerable<MealOfTheDayType> mealTypes,
        IEnumerable<Dish> dishes,
        IReadOnlyDictionary<Guid, string> emails)
    {
        var people = menu.People
            .OrderBy(x => x.Place)
            .Select(x => new MenuPersonGetDto(x.Place, emails[x.UserId]))
            .ToArray();

        return menu.MapToGetDto(mealTypes, dishes, people, _currentUser.CanChange(menu));
    }

    private Task<IReadOnlyDictionary<Guid, string>> GetEmails (CancellationToken cancellationToken, params Menu[] menus) =>
        UnitOfWork.UserRepository.GetEmailsAsync(
            menus.SelectMany(menu => menu.People).Select(person => person.UserId).Distinct(), cancellationToken);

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
