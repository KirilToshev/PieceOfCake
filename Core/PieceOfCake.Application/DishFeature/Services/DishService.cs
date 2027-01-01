using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;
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
    /// A private dish of someone else looks like it doesn't exist, except to people who own a menu with it or eat from one,
    /// and to reviewers while it waits for approval.
    /// </summary>
    protected override async Task<Result<Dish>> GetEntityAsync(Guid id, CancellationToken cancellationToken)
    {
        return await base.GetEntityAsync(id, cancellationToken)
            .Bind(async dish => await CanSee(dish, cancellationToken) ? dish : NotFound(id));
    }

    private async Task<bool> CanSee(Dish dish, CancellationToken cancellationToken) =>
        _currentUser.CanSee(dish)
        || await UnitOfWork.MenuRepository.AnyAsync(
            new MenuWithDishSpecification(dish.Id).And(
                new MenuOwnedBySpecification(_currentUser.Id).Or(new MenuWithPersonSpecification(_currentUser.Id))),
            cancellationToken);

    public async Task<Result<DishDto>> CreateAsync(DishCreateDto createDto, CancellationToken cancellationToken)
    {
        return await ValidateInputs(
                createDto,
                dish: null,
                _currentUser.Id,
                new ProductForDishSpecification(_currentUser.Id),
                (name, description, servingSize, mealTypes, ingredients, resources, pictures) =>
                    Dish.Create(_currentUser.Id, name, description, servingSize, mealTypes, ingredients, resources, pictures),
                cancellationToken)
            .Map(async dish =>
            {
                UnitOfWork.DishRepository.Insert(dish);
                await UnitOfWork.SaveAsync(cancellationToken);
                return await MapToGetDtoAsync(dish, cancellationToken);
            });
    }

    public async Task<Result<DishDto>> UpdateAsync(DishUpdateDto updateDto, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(updateDto.Id, cancellationToken)
            .Bind(CheckOwner)
            .Bind(async dish =>
            {
                var picturesBefore = dish.Pictures;
                // The new products get the owner of the dish, also when an administrator changes it.
                var result = await ValidateInputs(
                        updateDto,
                        dish,
                        dish.OwnerId,
                        new ProductForDishSpecification(dish),
                        (name, description, servingSize, mealTypes, ingredients, resources, pictures) => dish.Update(
                            name, description, servingSize, mealTypes, ingredients, resources, _currentUser.KeepsReview(dish), pictures),
                        cancellationToken)
                    .Check(dish => dish.Visibility == Visibility.Public
                        ? dish.PublishProductsAsync(I18N, UnitOfWork, cancellationToken)
                        : Task.FromResult(Result.Success()))
                    .Tap(async dish =>
                    {
                        Repository.Update(dish);
                        // Nobody can use these anymore, and they would still count for the space of whoever uploaded them.
                        foreach (var picture in picturesBefore.Except(dish.Pictures))
                            UnitOfWork.DishPictureRepository.Delete(picture);
                        await UnitOfWork.SaveAsync(cancellationToken);
                    })
                    .Map(dish => MapToGetDtoAsync(dish, cancellationToken));
                return result;
            });
    }

    /// <summary>
    /// Only the user's own dishes, also for administrators.
    /// </summary>
    public async Task<IReadOnlyCollection<DishDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var dishes = await Repository.GetAsync(new DishOwnedBySpecification(_currentUser.Id), cancellationToken);
        return await MapToGetDtosAsync(dishes, cancellationToken);
    }

    public async Task<Result<PageDto<DishDto>>> GetPageAsync(
        PageQueryDto query, bool isPrivate, bool includePrivate, CancellationToken cancellationToken)
    {
        if (includePrivate && !_currentUser.IsAdmin)
            return Result.Failure<PageDto<DishDto>>(I18N.UserErrors.OnlyAdminCanSearchPrivateDishes);

        var own = new DishOwnedBySpecification(_currentUser.Id);
        Specification<Dish> filter = new DishIsPublicSpecification();
        if (isPrivate)
        {
            filter = new DishIsPrivateSpecification();
            if (!includePrivate || string.IsNullOrWhiteSpace(query.Text))
                filter = filter.And(own);
        }

        return await query.ToPageRequest<Dish>(I18N)
            .Map(request => Repository.GetPageAsync(
                request with { Filter = filter, First = isPrivate ? own : null }, cancellationToken))
            .Map(async page => page.ToPageDto(await MapToGetDtosAsync(page.Items, cancellationToken)));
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
        var dishes = await Repository.GetAsync(new WithTextInNameSpecification<Dish>(text).And(visible), cancellationToken);
        return Result.Success((await MapToGetDtosAsync(dishes, cancellationToken)).BestMatches(text));
    }

    public async Task<Result<DishDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken).Map(dish => MapToGetDtoAsync(dish, cancellationToken));
    }

    public async Task<IReadOnlyCollection<DishDto>> GetAwaitingApprovalAsync(CancellationToken cancellationToken)
    {
        var dishes = await Repository.GetAsync(new DishAwaitsApprovalSpecification(), cancellationToken);
        return await MapToGetDtosAsync([.. dishes.OrderBy(x => x.Review.RequestedAt)], cancellationToken);
    }

    public Task<Result<DishDto>> AskForApprovalAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeRequestAsync(id, dish => dish.SubmitForApproval(DateTimeOffset.UtcNow), cancellationToken);

    public Task<Result<DishDto>> WithdrawFromApprovalAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeRequestAsync(id, dish => dish.WithdrawFromApproval(I18N), cancellationToken);

    private async Task<Result<DishDto>> ChangeRequestAsync(Guid id, Func<Dish, Result> change, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Ensure(dish => _currentUser.CanAskForApproval(dish), I18N.UserErrors.OnlyOwnerCanAskForReview)
            .Check(change)
            .Map(async dish =>
            {
                Repository.Update(dish);
                await UnitOfWork.SaveAsync(cancellationToken);
                return await MapToGetDtoAsync(dish, cancellationToken);
            });
    }

    public Task<Result> ApproveAsync(Guid id, DishApproveDto approveDto, CancellationToken cancellationToken) =>
        ReviewAsync(
            id,
            approveDto.RequestedAt,
            dish => dish.ApproveAsync(_currentUser.Id, DateTimeOffset.UtcNow, I18N, UnitOfWork, cancellationToken),
            cancellationToken);

    public Task<Result> RejectAsync(Guid id, DishRejectDto rejectDto, CancellationToken cancellationToken) =>
        ReviewAsync(
            id,
            rejectDto.RequestedAt,
            dish => Task.FromResult(dish.Reject(_currentUser.Id, rejectDto.Reason, DateTimeOffset.UtcNow, I18N)),
            cancellationToken);

    /// <summary>
    /// The owner can change the dish and ask again while a reviewer still reads the old recipe. Then the time is different.
    /// </summary>
    private async Task<Result> ReviewAsync(
        Guid id, DateTimeOffset? requestedAt, Func<Dish, Task<Result>> review, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Ensure(dish => dish.Review.RequestedAt == requestedAt, I18N.UserErrors.DishReviewIsOutdated)
            .Check(review)
            .Tap(async dish =>
            {
                Repository.Update(dish);
                await UnitOfWork.SaveAsync(cancellationToken);
            });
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

    private async Task<DishDto> MapToGetDtoAsync(Dish dish, CancellationToken cancellationToken) =>
        (await MapToGetDtosAsync([dish], cancellationToken)).Single();

    private async Task<IReadOnlyCollection<DishDto>> MapToGetDtosAsync(IReadOnlyCollection<Dish> dishes, CancellationToken cancellationToken)
    {
        // One question to the database for the names in all reviews.
        var userIds = _currentUser.CanSeeReviewer
            ? dishes.Where(_currentUser.CanSeeReview).SelectMany(x => new[] { x.Review.ReviewerId, FindPrivateOwner(x) }).OfType<Guid>().Distinct().ToList()
            : [];
        var names = userIds.Count > 0
            ? await UnitOfWork.UserRepository.GetNamesAsync(userIds, cancellationToken)
            : new Dictionary<Guid, string>();
        UserNameDto? FindUser(Guid? id) => id is { } userId && names.TryGetValue(userId, out var name) ? new UserNameDto(userId, name) : null;

        return dishes.Select(dish => dish.MapToGetDto(
                _currentUser.IsOwner(dish),
                _currentUser.CanChange(dish),
                _currentUser.CanSeeReview(dish) ? MapToReviewDto(dish, FindUser(dish.Review.ReviewerId), FindUser(FindPrivateOwner(dish))) : null))
            .ToArray().AsReadOnly();
    }

    private static Guid? FindPrivateOwner(Dish dish) => dish.Visibility == Visibility.Private ? dish.OwnerId : null;

    private DishReviewDto MapToReviewDto(Dish dish, UserNameDto? reviewer, UserNameDto? owner)
    {
        var state = dish.DishState.State;
        var canAsk = _currentUser.CanAskForApproval(dish);
        var canApprove = _currentUser.CanApprove(dish);
        return new DishReviewDto
        {
            RequestedAt = dish.Review.RequestedAt,
            ReviewedAt = dish.Review.ReviewedAt,
            RejectionReason = dish.Review.RejectionReason,
            Reviewer = reviewer,
            Owner = owner,
            NewProductIds = canApprove
                ? [.. dish.Ingredients.Select(x => x.Product).Where(x => x.Visibility == Visibility.Private).Select(x => x.Id)]
                : [],
            CanAsk = canAsk && state == DishState.Draft,
            CanWithdraw = canAsk && state == DishState.AwaitingApproval,
            CanApprove = canApprove,
            CanReject = _currentUser.CanReject(dish),
            EndsWithChange = _currentUser.CanChange(dish)
                && !_currentUser.KeepsReview(dish)
                && state is DishState.AwaitingApproval or DishState.Active
        };
    }

    private Result<Dish> CheckOwner(Dish dish) =>
        _currentUser.CanChange(dish)
            ? dish
            : Result.Failure<Dish>(I18N.GenereteSentence(
                x => dish.Visibility == Visibility.Public ? x.UserErrors.OnlyOwnerOrEditorCanChange : x.UserErrors.OnlyOwnerCanChange,
                x => x.CommonTerms.Dish));

    private async Task<Result<Dish>> ValidateInputs(
        DishCreateDto createDto,
        Dish? dish,
        Guid? ownerId,
        ProductForDishSpecification forDish,
        Func<string, string, byte, IEnumerable<MealOfTheDayType>, IEnumerable<Ingredient>, IResources, IReadOnlyCollection<DishPicture>?, Result<Dish>> callbackCreateFunc,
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

        var pictures = await FindPicturesAsync(createDto.PictureIds, dish, cancellationToken);
        if (createDto.PictureIds is not null && pictures is null)
            errors.Add(I18N.UserErrors.PictureNotFound);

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
            I18N,
            pictures);
    }

    /// <summary>
    /// Those of the dish itself, and new ones of the user. Nobody can use a picture of another dish, which they may not even see.
    /// </summary>
    /// <returns>Null when one of them isn't there.</returns>
    private async Task<IReadOnlyCollection<DishPicture>?> FindPicturesAsync(IReadOnlyList<Guid>? ids, Dish? dish, CancellationToken cancellationToken)
    {
        if (ids is null)
            return null;

        var pictures = (dish?.Pictures ?? []).ToDictionary(x => x.Id);
        var newIds = ids.Except(pictures.Keys).ToList();
        if (newIds.Count > 0)
        {
            var uploaded = await UnitOfWork.DishPictureRepository.GetAsync(
                new ByIdsSpecification<DishPicture>(newIds).And(new UnusedPictureSpecification(_currentUser.Id)), cancellationToken);
            foreach (var picture in uploaded)
                pictures.Add(picture.Id, picture);
        }

        return ids.All(pictures.ContainsKey) ? [.. ids.Distinct().Select(x => pictures[x])] : null;
    }
}
