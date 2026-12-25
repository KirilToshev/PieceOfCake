using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Specifications;

namespace PieceOfCake.Core.IngredientFeature.Entities;

public class Product : GuidEntity
{
    protected Product ()
    {

    }

    private Product (Name name)
    {
        Name = name;
    }

    public virtual Name Name { get; private set; }

    public static async Task<Result<Product>> CreateAsync (string name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = await ValidateNameAsync(name, null, resources, unitOfWork, cancellationToken);
        return nameResult.Map(validName => new Product(validName));
    }

    public virtual async Task<Result<Product>> UpdateAsync (string name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = await ValidateNameAsync(name, Id, resources, unitOfWork, cancellationToken);
        if (nameResult.IsFailure)
            return nameResult.ConvertFailure<Product>();

        Name = nameResult.Value;
        return Result.Success(this);
    }

    /// <param name="currentId">The entity being renamed, which may keep its own name. Null when creating.</param>
    private static async Task<Result<Name>> ValidateNameAsync (string? name, Guid? currentId, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = Name.Create(name, resources, x => x.CommonTerms.Product, Constants.FIFTY);
        if (nameResult.IsFailure)
            return nameResult;

        var product = await unitOfWork.ProductRepository.FirstOrDefaultAsync(new ProductByNameSpecification(nameResult.Value), cancellationToken);
        if (product != null && product.Id != currentId)
            return Result.Failure<Name>(resources.GenereteSentence(x => x.UserErrors.NameAlreadyExists, x => product.Name));

        return nameResult;
    }
}
