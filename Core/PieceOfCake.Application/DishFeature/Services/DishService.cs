using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.ValueObjects;
using PieceOfCake.Core.MenuFeature.Specifications;
using PieceOfCake.Application.Common;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Application.DishFeature.Dtos.Mapping;

namespace PieceOfCake.Application.DishFeature.Services;

public class DishService : BaseService<IDishRepository, Dish>, IDishService
{
    private readonly ICurrentUser _currentUser;

    protected override IDishRepository Repository => UnitOfWork.DishRepository;

    public DishService(
        IResources resources,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
        : base(resources, unitOfWork)
    {
        _currentUser = currentUser;
    }

    /// <summary>
    /// A private dish of someone else looks like it doesn't exist, except to people who own a menu with it or eat from one.
    /// </summary>
    protected override async Task<Result<Dish>> GetEntityAsync(Guid id, CancellationToken cancellationToken)
    {
        return await base.GetEntityAsync(id, cancellationToken)
            .Bind(async dish => await CanSee(dish, cancellationToken) ? dish : NotFound(id));
    }

    private async Task<bool> CanSee(Dish dish, CancellationToken cancellationToken) =>
        dish.Visibility == DishVisibility.Public
        || _currentUser.CanChange(dish)
        || await UnitOfWork.MenuRepository.AnyAsync(
            new MenuWithDishSpecification(dish.Id).And(
                new MenuOwnedBySpecification(_currentUser.Id).Or(new MenuWithPersonSpecification(_currentUser.Id))),
            cancellationToken);

    public async Task<Result<DishDto>> CreateAsync(DishCreateDto createDto, CancellationToken cancellationToken)
    {
        return await ValidateInputs(
                createDto,
                (name, description, servingSize, mealTypes, ingredients, resources) =>
                    Dish.Create(_currentUser.Id, name, description, servingSize, mealTypes, ingredients, resources),
                cancellationToken)
            .Map(async dish =>
            {
                UnitOfWork.DishRepository.Insert(dish);
                await UnitOfWork.SaveAsync(cancellationToken);
                return MapToGetDto(dish);
            });
    }

    public async Task<Result<DishDto>> UpdateAsync(DishUpdateDto updateDto, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(updateDto.Id, cancellationToken)
            .Bind(CheckOwner)
            .Bind(async dish =>
            {
                var result = await ValidateInputs(updateDto, dish.Update, cancellationToken)
                    .Tap(async dish =>
                    {
                        Repository.Update(dish);
                        await UnitOfWork.SaveAsync(cancellationToken);
                    })
                    .Map(MapToGetDto);
                return result;
            });
    }

    /// <summary>
    /// Only the user's own dishes, also for administrators.
    /// </summary>
    public async Task<IReadOnlyCollection<DishDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var dishes = await Repository.GetAsync(new DishOwnedBySpecification(_currentUser.Id), cancellationToken);
        return dishes.Select(MapToGetDto).ToArray().AsReadOnly();
    }

    public async Task<Result<IReadOnlyCollection<DishDto>>> SearchAsync(string? text, bool includePrivate, CancellationToken cancellationToken)
    {
        if (includePrivate && !_currentUser.IsAdmin)
            return Result.Failure<IReadOnlyCollection<DishDto>>(I18N.GenereteSentence(x => x.UserErrors.OnlyAdminCanSearchPrivateDishes));

        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
            return Result.Success<IReadOnlyCollection<DishDto>>([]);

        var visible = new DishOwnedBySpecification(_currentUser.Id).Or(new DishIsPublicSpecification());
        if (includePrivate)
            visible = visible.Or(new DishIsPrivateSpecification());
        var dishes = await Repository.GetAsync(new DishWithTextInNameSpecification(text).And(visible), cancellationToken);
        return Result.Success(dishes.Select(MapToGetDto).BestMatches(text));
    }

    public async Task<Result<DishDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken).Map(MapToGetDto);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(CheckOwner)
            .Bind(async dish =>
            {
                var menus = await UnitOfWork.MenuRepository
                    .CountAsync(new MenuWithDishSpecification(dish.Id), cancellationToken);
                var notInUse = CheckNotInUse(x => x.CommonTerms.Dish, menus: menus);
                if (notInUse.IsFailure)
                    return notInUse;

                Repository.Delete(dish);
                await UnitOfWork.SaveAsync(cancellationToken);
                return Result.Success();
            });
    }

    private DishDto MapToGetDto(Dish dish) => dish.MapToGetDto(_currentUser.CanChange(dish));

    private Result<Dish> CheckOwner(Dish dish) =>
        _currentUser.CanChange(dish)
            ? dish
            : Result.Failure<Dish>(I18N.GenereteSentence(
                x => dish.Visibility == DishVisibility.Public ? x.UserErrors.OnlyOwnerOrEditorCanChange : x.UserErrors.OnlyOwnerCanChange,
                x => x.CommonTerms.Dish));

    private async Task<Result<Dish>> ValidateInputs(
        DishCreateDto createDto,
        Func<string, string, byte, IEnumerable<MealOfTheDayType>, IEnumerable<Ingredient>, IResources, Result<Dish>> callbackCreateFunc,
        CancellationToken cancellationToken)
    {
        //TODO: Implement cacheing
        var measureUnitIds = createDto.IngredientsDtos.Select(x => x.MeasureUnitId).Distinct();
        var productIds = createDto.IngredientsDtos.Select(x => x.ProductId).Distinct();
        var mealTypeIds = createDto.MealOfTheDayTypeIds.Distinct();

        var measureUnitEntities = await UnitOfWork.MeasureUnitRepository
            .GetAsync(new ByIdsSpecification<MeasureUnit>(measureUnitIds), cancellationToken);
        var productEntities = await UnitOfWork.ProductRepository
            .GetAsync(new ByIdsSpecification<Product>(productIds), cancellationToken);
        var mealTypeEntities = await UnitOfWork.MealOfTheDayTypeRepository
            .GetAsync(new ByIdsSpecification<MealOfTheDayType>(mealTypeIds), cancellationToken);

        var errors = new List<string>();

        var invalidMeasureUnitIds = measureUnitIds.Except(measureUnitEntities.Select(x => x.Id));
        if(invalidMeasureUnitIds.Any())
        {
            errors.Add(I18N.GenereteSentence(
                x => x.UserErrors.IdNotFound,
                x => string.Join("; ", invalidMeasureUnitIds)));
        }
        
        var invalidProductIds = productIds.Except(productEntities.Select(x => x.Id));
        if(invalidProductIds.Any())
        {
            errors.Add(I18N.GenereteSentence(
                x => x.UserErrors.IdNotFound,
                x => string.Join("; ", invalidProductIds)));
        }
        
        var invalidMealTypeIds = mealTypeIds.Except(mealTypeEntities.Select(x => x.Id));
        if(invalidMealTypeIds.Any())
        {
            errors.Add(I18N.GenereteSentence(
                x => x.UserErrors.IdNotFound,
                x => string.Join("; ", invalidMealTypeIds)));
        }

        if(errors.Any())
            return Result.Failure<Dish>(string.Join("; ", errors));

        var ingredients = new List<Ingredient>(20);

        var mappedMealOfTheDayTypes = mealTypeEntities
            .IntersectBy(createDto.MealOfTheDayTypeIds, x => x.Id);

        foreach(var ingredientDto in createDto.IngredientsDtos)
        {
            var measureUnit = measureUnitEntities.First(mu => mu.Id == ingredientDto.MeasureUnitId);
            var product = productEntities.First(product => product.Id == ingredientDto.ProductId);

            var ingredientResult = Ingredient.Create(ingredientDto.Quantity, measureUnit, product, I18N);
            if(ingredientResult.IsFailure)
            {
                errors.Add(ingredientResult.Error);
                continue;
            }

            ingredients.Add(ingredientResult.Value);
        }

        if(errors.Any())
            return Result.Failure<Dish>(string.Join("; ", errors));

        return callbackCreateFunc(
            createDto.Name,
            createDto.Description,
            createDto.ServingSize,
            mappedMealOfTheDayTypes,
            ingredients,
            I18N);
    }
}
