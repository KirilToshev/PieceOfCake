using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.DishFeature.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.ValueObjects;
using PieceOfCake.Core.MenuFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Entities;

public class Dish : GuidEntity, IOwned, INamed
{
    public const int MaxPictures = 5;

    private List<Ingredient> _ingredients = [];
    private readonly List<DishPicture> _pictures = [];
    private List<Menu> _menus = [];

    protected Dish ()
    {

    }

    protected Dish (
        Guid? ownerId,
        Name name,
        string description,
        byte servingSize,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IEnumerable<Ingredient> ingredients,
        IReadOnlyCollection<DishPicture> pictures,
        IResources resources)
    {
        OwnerId = ownerId;
        Name = name;
        Description = description;
        DishState = new States.DraftState(resources);
        Visibility = Visibility.Private;
        Review = new DishReview();
        _ingredients = ingredients.ToList();
        ServingSize = servingSize;
        MealOfTheDayTypes = mealOfTheDayTypes.ToList();
        SetPictures(pictures);
    }

    /// <summary>
    /// The user who added the dish. The starting dishes have no owner.
    /// </summary>
    public Guid? OwnerId { get; protected set; }

    public Name Name { get; protected set; }
    public string Description { get; protected set; }
    public byte ServingSize { get; protected set; }
    public IEnumerable<MealOfTheDayType> MealOfTheDayTypes { get; protected set; }

    public States.DishState DishState { get; protected set; }

    /// <summary>
    /// Private until someone approves the dish.
    /// </summary>
    public Visibility Visibility { get; protected set; }

    /// <summary>
    /// The request to make the dish public, and what the reviewer decided.
    /// </summary>
    public DishReview Review { get; protected set; }

    public virtual IReadOnlyCollection<Ingredient> Ingredients => _ingredients.ToList().AsReadOnly();

    /// <summary>
    /// In the order that the owner chose. The first one is for lists.
    /// </summary>
    public virtual IReadOnlyCollection<DishPicture> Pictures => _pictures.OrderBy(x => x.Position).ToList().AsReadOnly();

    public virtual IReadOnlyCollection<Menu> Menus => _menus.ToList().AsReadOnly();

    public static Result<Dish> Create (
        Guid? ownerId,
        string name,
        string description,
        byte servingSize,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IEnumerable<Ingredient> ingredients,
        IResources resources,
        IReadOnlyCollection<DishPicture>? pictures = null)
    {
        var nameResult = Name.Create(name, resources, x => x.CommonTerms.Dish, Constants.FIFTY, Constants.TWO);
        if (nameResult.IsFailure)
            return nameResult.ConvertFailure<Dish>();

        if (string.IsNullOrWhiteSpace(description))
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.DescriptionIsMandatory, x => x.CommonTerms.Dish));

        if (servingSize < 1)
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.ServingSizeMustBeGraterThanOne));

        if (servingSize >= byte.MaxValue)
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.ServingSizeMustBeLessThanByteLimit, x => $"{byte.MaxValue - 1}"));

        if (description.Length > Constants.TEN_THOUSAND)
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.DescriptionExceedsMaxLength, x => x.CommonTerms.Dish, x => $"{Constants.TEN_THOUSAND}"));

        if (!mealOfTheDayTypes.Any())
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.DishMustHaveMenuOfTheDayType));

        if (mealOfTheDayTypes.HasDuplicates())
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.MealOfTheDayTypeAlreadyExists));

        if (!ingredients.Any())
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.DishMustHaveIngredients));

        if (ingredients.DistinctBy(x => x.Product).Count() != ingredients.Count())
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.IngredientAlreadyExists));

        if (pictures?.Count > MaxPictures)
            return Result.Failure<Dish>(resources.GenereteSentence(x => x.UserErrors.DishHasTooManyPictures, x => $"{MaxPictures}"));

        return Result.Success(new Dish(
            ownerId, nameResult.Value, description, servingSize, mealOfTheDayTypes, ingredients, pictures ?? [], resources));
    }

    /// <summary>
    /// Another recipe or a new picture needs a new review. Taking away pictures, or another order, doesn't.
    /// </summary>
    /// <param name="keepsReview">
    /// We trust whoever makes this change. So a public dish stays public, and one that waits for approval keeps waiting.
    /// </param>
    /// <param name="pictures">All pictures that the dish should have, in their order. Without them, it keeps the ones it has.</param>
    public Result<Dish> Update (
        string name,
        string description,
        byte servingSize,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypes,
        IEnumerable<Ingredient> ingredients,
        IResources resources,
        bool keepsReview = false,
        IReadOnlyCollection<DishPicture>? pictures = null)
    {
        return DishState.Draft(() =>
        {
            pictures ??= Pictures;
            var dishResult = Create(OwnerId, name, description, servingSize, mealOfTheDayTypes, ingredients, resources, pictures);
            if (dishResult.IsFailure)
                return dishResult;

            var changed = dishResult.Value;
            keepsReview |= HasSameRecipe(changed) && pictures.All(_pictures.Contains);

            Name = changed.Name;
            Description = changed.Description;
            ServingSize = changed.ServingSize;
            MealOfTheDayTypes = changed.MealOfTheDayTypes;
            _ingredients = changed._ingredients;
            SetPictures(pictures);

            return Result.Success();
        }).Map(draftState =>
        {
            if (!keepsReview || (Visibility == Visibility.Private && !Review.IsWaiting))
                BecomeDraft(draftState);
            return this;
        });
    }

    /// <summary>
    /// Another order of the ingredients is still the same recipe.
    /// </summary>
    private bool HasSameRecipe (Dish other) =>
        Name.Value == other.Name.Value
        && Description == other.Description
        && ServingSize == other.ServingSize
        && MealOfTheDayTypes.ToHashSet().SetEquals(other.MealOfTheDayTypes)
        && _ingredients.ToHashSet().SetEquals(other._ingredients);

    private void SetPictures (IReadOnlyCollection<DishPicture> pictures)
    {
        _pictures.RemoveAll(x => !pictures.Contains(x));
        _pictures.AddRange(pictures.Except(_pictures).ToList());
        foreach (var (position, picture) in pictures.Index())
            picture.Position = position;
    }

    public Result SubmitForApproval (DateTimeOffset now)
    {
        return DishState
            .AwaitingApproval(() => Result.Success())
            .Tap(awaitingApprovalState =>
            {
                DishState = awaitingApprovalState;
                Review.Request(now);
            });
    }

    /// <summary>
    /// Takes back the request for approval, so the dish stays private.
    /// </summary>
    public Result WithdrawFromApproval (IResources resources)
    {
        if (!Review.IsWaiting)
            return Result.Failure(resources.UserErrors.DishReviewIsOutdated);

        return DishState.Draft(() => Result.Success()).Tap(BecomeDraft);
    }

    private void BecomeDraft (States.DishState draftState)
    {
        DishState = draftState;
        Visibility = Visibility.Private;
        Review.Clear();
    }

    /// <summary>
    /// Makes the dish public, together with its products.
    /// </summary>
    /// <param name="reviewerId">Empty when nobody has to review the dish, because it is there from the start.</param>
    public async Task<Result> ApproveAsync (
        Guid? reviewerId, DateTimeOffset now, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (!Review.IsWaiting)
            return Result.Failure(resources.UserErrors.DishReviewIsOutdated);

        return await DishState.Active(() => Result.Success())
            .Check(_ => PublishProductsAsync(resources, unitOfWork, cancellationToken))
            .Tap(activeState =>
            {
                DishState = activeState;
                Visibility = Visibility.Public;
                if (reviewerId is { } id)
                    Review.Approve(id, now);
                else
                    Review.Clear();
            });
    }

    /// <summary>
    /// Everyone can see all ingredients of a public dish. So this is also needed when a public dish gets a new product.
    /// </summary>
    public async Task<Result> PublishProductsAsync (IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        foreach (var product in _ingredients.Select(x => x.Product))
        {
            var result = await product.PublishAsync(resources, unitOfWork, cancellationToken);
            if (result.IsFailure)
                return result;
        }

        return Result.Success();
    }

    /// <summary>
    /// The recipe stays the same, so this needs no new review. The caller checks that the dish doesn't get the same product twice.
    /// </summary>
    internal void ReplaceProducts (IReadOnlyCollection<Product> replaced, Product replacement)
    {
        foreach (var ingredient in _ingredients.Where(x => replaced.Contains(x.Product)))
            ingredient.ReplaceProduct(replacement);
    }

    /// <summary>
    /// Also takes back an earlier approval. The products stay public then, because others may use them by now.
    /// </summary>
    public Result Reject (Guid reviewerId, string? reason, DateTimeOffset now, IResources resources)
    {
        if (Visibility == Visibility.Private && !Review.IsWaiting)
            return Result.Failure(resources.UserErrors.DishReviewIsOutdated);

        if (!CanBeRejected)
            return Result.Failure(resources.UserErrors.DishWithoutOwner);

        return DishState
            .Rejected(() => Review.Reject(reviewerId, reason, now, resources))
            .Tap(rejectedState =>
            {
                DishState = rejectedState;
                Visibility = Visibility.Private;
            });
    }

    /// <summary>
    /// Without an owner, nobody would improve a public dish, and only administrators would still see it.
    /// </summary>
    public bool CanBeRejected => OwnerId is not null || Visibility == Visibility.Private;
}
