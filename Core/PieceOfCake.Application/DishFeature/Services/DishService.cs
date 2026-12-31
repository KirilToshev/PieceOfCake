using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Specifications;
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
        dish.Visibility == Visibility.Public
        || _currentUser.CanChange(dish)
        || await UnitOfWork.MenuRepository.AnyAsync(
            new MenuWithDishSpecification(dish.Id).And(
                new MenuOwnedBySpecification(_currentUser.Id).Or(new MenuWithPersonSpecification(_currentUser.Id))),
            cancellationToken);

    public async Task<Result<DishDto>> CreateAsync(DishCreateDto createDto, CancellationToken cancellationToken)
    {
        return await ValidateInputs(
                createDto,
                _currentUser.Id,
                new ProductForDishSpecification(_currentUser.Id),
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
                // The new products get the owner of the dish, also when an administrator changes it.
                var result = await ValidateInputs(updateDto, dish.OwnerId, new ProductForDishSpecification(dish), dish.Update, cancellationToken)
                    .Check(dish => dish.Visibility == Visibility.Public
                        ? dish.PublishProductsAsync(I18N, UnitOfWork, cancellationToken)
                        : Task.FromResult(Result.Success()))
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
                x => dish.Visibility == Visibility.Public ? x.UserErrors.OnlyOwnerOrEditorCanChange : x.UserErrors.OnlyOwnerCanChange,
                x => x.CommonTerms.Dish));

    private async Task<Result<Dish>> ValidateInputs(
        DishCreateDto createDto,
        Guid? ownerId,
        ProductForDishSpecification forDish,
        Func<string, string, byte, IEnumerable<MealOfTheDayType>, IEnumerable<Ingredient>, IResources, Result<Dish>> callbackCreateFunc,
        CancellationToken cancellationToken)
    {
        //TODO: Implement cacheing
        var measureUnitIds = createDto.IngredientsDtos.Select(x => x.MeasureUnitId).Distinct();
        var productIds = createDto.IngredientsDtos.Select(x => x.ProductId).OfType<Guid>().Distinct();
        var mealTypeIds = createDto.MealOfTheDayTypeIds.Distinct();

        var measureUnitEntities = await UnitOfWork.MeasureUnitRepository
            .GetAsync(new ByIdsSpecification<MeasureUnit>(measureUnitIds), cancellationToken);
        var productEntities = await UnitOfWork.ProductRepository
            .GetAsync(new ByIdsSpecification<Product>(productIds).And(forDish), cancellationToken);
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

        if (createDto.IngredientsDtos.Any(x => x.ProductId is null == string.IsNullOrWhiteSpace(x.ProductName)))
            errors.Add(I18N.UserErrors.IngredientNeedsProduct);

        if(errors.Any())
            return Result.Failure<Dish>(string.Join("; ", errors));

        var productsByName = new Dictionary<string, Product>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in createDto.IngredientsDtos.Select(x => x.ProductName?.Trim()).Where(x => !string.IsNullOrEmpty(x)))
        {
            // The same new name can be there twice. Then the dish is refused, as with any other product.
            if (productsByName.ContainsKey(name!))
                continue;

            var productResult = await Product.FindOrAddAsync(ownerId, name!, forDish, I18N, UnitOfWork, cancellationToken);
            if (productResult.IsFailure)
                return productResult.ConvertFailure<Dish>();
            productsByName.Add(name!, productResult.Value);
        }

        var ingredients = new List<Ingredient>(20);

        var mappedMealOfTheDayTypes = mealTypeEntities
            .IntersectBy(createDto.MealOfTheDayTypeIds, x => x.Id);

        foreach(var ingredientDto in createDto.IngredientsDtos)
        {
            var measureUnit = measureUnitEntities.First(mu => mu.Id == ingredientDto.MeasureUnitId);
            var product = ingredientDto.ProductId is { } productId
                ? productEntities.First(product => product.Id == productId)
                : productsByName[ingredientDto.ProductName!.Trim()];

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
