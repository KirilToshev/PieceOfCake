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
            .Bind(menu => _currentUser.CanChange(menu) ? menu : NotFound(id));

    public async Task<IReadOnlyCollection<MenuGetDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var menus = _currentUser.IsAdmin
            ? await Repository.GetAsync(cancellationToken)
            : await Repository.GetAsync(new MenuOwnedBySpecification(_currentUser.Id), cancellationToken);
        var data = await GetMenuAdditionalData(cancellationToken, menus.ToArray());
        return menus.Select(x => x.MapToGetDto(data.mealTypes, data.dishes))
            .ToArray()
            .AsReadOnly();
    }

    public async Task<Result<MenuGetDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken);
        if(menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();
        var data = await GetMenuAdditionalData(cancellationToken, menuResult.Value);
        return menuResult.Value.MapToGetDto(data.mealTypes, data.dishes);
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
                return menu.MapToGetDto(
                    mealTypes,
                    Enumerable.Empty<Dish>());
            });
    }

    public async Task<Result<MenuGetDto>> UpdateAsync (MenuUpdateDto updateDto, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(updateDto.Id, cancellationToken);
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
                return updatedMenu.MapToGetDto(
                    mealTypes,
                    Enumerable.Empty<Dish>());
            });
    }

    public async Task<Result> DeleteAsync (Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Tap(async menu =>
            {
                Repository.Delete(menu);
                await UnitOfWork.SaveAsync(cancellationToken);
            });
    }

    public async Task<Result<MenuGetDto>> GenerateDishesListAsync (Guid id, CancellationToken cancellationToken)
    {
        var menuResult = await GetEntityAsync(id, cancellationToken);
        if (menuResult.IsFailure)
            return menuResult.ConvertFailure<MenuGetDto>();
        var menu = menuResult.Value;

        var result = await menu.GenerateCalendar(UnitOfWork.DishRepository, I18N, cancellationToken);
        if (result.IsFailure)
            return result.ConvertFailure<MenuGetDto>();

        Repository.Update(menu);
        await UnitOfWork.SaveAsync(cancellationToken);

        return menu.MapToGetDto(menu.MealOfTheDayTypes, menu.Dishes);
    }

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
