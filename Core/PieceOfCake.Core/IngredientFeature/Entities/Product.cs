using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Specifications;

namespace PieceOfCake.Core.IngredientFeature.Entities;

/// <remarks>
/// Two people can have private products with the same name, because they don't see each other's. A public product replaces
/// all private ones with its name, so nobody ever sees the same name twice in their own list.
/// </remarks>
public class Product : GuidEntity, IOwned, INamed
{
    protected Product ()
    {

    }

    private Product (Guid? ownerId, Name name, Visibility visibility)
    {
        OwnerId = ownerId;
        Name = name;
        Visibility = visibility;
    }

    /// <summary>
    /// The user who added the product. The starting products have no owner, and neither do those from before 2026-12-31.
    /// </summary>
    public Guid? OwnerId { get; private set; }

    public virtual Name Name { get; private set; }

    /// <summary>
    /// A public product never becomes private again, because others can use it by then.
    /// </summary>
    public Visibility Visibility { get; private set; }

    public static async Task<Result<Product>> CreateAsync (
        Guid? ownerId, string name, Visibility visibility, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = ValidateName(name, resources);
        if (nameResult.IsFailure)
            return nameResult.ConvertFailure<Product>();

        var product = new Product(ownerId, nameResult.Value, visibility);
        return await product.CheckNameIsFreeAsync(product.Name, visibility, resources, unitOfWork, cancellationToken)
            .Bind(() => visibility == Visibility.Public
                ? product.ReplacePrivateOnesAsync(product.Name, resources, unitOfWork, cancellationToken)
                : Task.FromResult(Result.Success()))
            .Map(() => product);
    }

    /// <summary>
    /// For someone who types the name of a product in a dish: the one that the dish can already use, or else a new private one.
    /// The new one is stored together with the dish.
    /// </summary>
    /// <param name="ownerId">The owner of the dish, who also gets the new product.</param>
    /// <param name="forDish">The products that the dish can use.</param>
    public static async Task<Result<Product>> FindOrAddAsync (
        Guid? ownerId, string name, ProductForDishSpecification forDish, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = ValidateName(name, resources);
        if (nameResult.IsFailure)
            return nameResult.ConvertFailure<Product>();

        var product = await unitOfWork.ProductRepository.FirstOrDefaultAsync(
            new ProductByNameSpecification(nameResult.Value).And(forDish), cancellationToken);
        return product is null
            ? await CreateAsync(ownerId, name, Visibility.Private, resources, unitOfWork, cancellationToken).Tap(unitOfWork.ProductRepository.Insert)
            : product;
    }

    public virtual async Task<Result<Product>> UpdateAsync (string name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        return await ValidateName(name, resources)
            .Check(newName => CheckNameIsFreeAsync(newName, Visibility, resources, unitOfWork, cancellationToken))
            .Check(newName => Visibility == Visibility.Public
                ? ReplacePrivateOnesAsync(newName, resources, unitOfWork, cancellationToken)
                : Task.FromResult(Result.Success()))
            .Map(newName =>
            {
                Name = newName;
                return this;
            });
    }

    /// <summary>
    /// Makes the product public, for good.
    /// </summary>
    internal async Task<Result> PublishAsync (IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (Visibility == Visibility.Public)
            return Result.Success();

        return await CheckNameIsFreeAsync(Name, Visibility.Public, resources, unitOfWork, cancellationToken)
            .Bind(() => ReplacePrivateOnesAsync(Name, resources, unitOfWork, cancellationToken))
            .Tap(() => Visibility = Visibility.Public);
    }

    private static Result<Name> ValidateName (string? name, IResources resources) =>
        Name.Create(name, resources, x => x.CommonTerms.Product, Constants.FIFTY);

    /// <summary>
    /// Only looks at the products that the owner can see. A name that someone else uses for a private product is free,
    /// and the answer doesn't give that product away.
    /// </summary>
    private async Task<Result> CheckNameIsFreeAsync (
        Name name, Visibility visibility, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Specification<Product> rivals = new ProductIsPublicSpecification();
        if (visibility == Visibility.Private && OwnerId is { } ownerId)
            rivals = rivals.Or(new ProductOwnedBySpecification(ownerId));

        var product = await unitOfWork.ProductRepository.FirstOrDefaultAsync(new ProductByNameSpecification(name).And(rivals), cancellationToken);
        // The product itself may keep its own name, for example with a capital letter.
        return product is null || product.Id == Id
            ? Result.Success()
            : Result.Failure(resources.GenereteSentence(x => x.UserErrors.NameAlreadyExists, x => product.Name));
    }

    /// <summary>
    /// Lets all dishes with a private product of this name use this product instead, and deletes the private ones.
    /// </summary>
    private async Task<Result> ReplacePrivateOnesAsync (Name name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var products = await unitOfWork.ProductRepository.GetAsync(
            new ProductByNameSpecification(name).And(new ProductIsPrivateSpecification()), cancellationToken);
        var replaced = products.Where(x => x.Id != Id).ToList();
        if (replaced.Count == 0)
            return Result.Success();

        var dishes = await unitOfWork.DishRepository.GetAsync(new DishWithProductSpecification(replaced.Select(x => x.Id)), cancellationToken);
        // They would have the same product twice. Only their owners know what to do with the two amounts.
        var dishesWithBoth = dishes.Count(dish => dish.Ingredients.Count(x => x.Product == this || replaced.Contains(x.Product)) > 1);
        if (dishesWithBoth > 0)
            return Result.Failure(resources.GenereteSentence(
                x => x.UserErrors.ProductsAreInSameDish, x => name, x => x.CommonTerms.Dishes(dishesWithBoth)));

        foreach (var dish in dishes)
        {
            dish.ReplaceProducts(replaced, this);
            unitOfWork.DishRepository.Update(dish);
        }

        foreach (var product in replaced)
            unitOfWork.ProductRepository.Delete(product);
        return Result.Success();
    }
}
