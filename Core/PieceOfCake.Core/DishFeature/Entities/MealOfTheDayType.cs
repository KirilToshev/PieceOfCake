using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.DishFeature.Specifications;

namespace PieceOfCake.Core.DishFeature.Entities;
public class MealOfTheDayType : GuidEntity
{
    protected MealOfTheDayType ()
    {

    }

    private MealOfTheDayType (Name name)
    {
        Name = name;
    }

    public virtual Name Name { get; private set; }

    public static async Task<Result<MealOfTheDayType>> Create (string? name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = await ValidateNameAsync(name, null, resources, unitOfWork, cancellationToken);
        return nameResult.Map(validName => new MealOfTheDayType(validName));
    }

    public virtual async Task<Result<MealOfTheDayType>> UpdateAsync (string? name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = await ValidateNameAsync(name, Id, resources, unitOfWork, cancellationToken);
        if (nameResult.IsFailure)
            return nameResult.ConvertFailure<MealOfTheDayType>();

        Name = nameResult.Value;
        return Result.Success(this);
    }

    /// <param name="currentId">The entity being renamed, which may keep its own name. Null when creating.</param>
    private static async Task<Result<Name>> ValidateNameAsync (string? name, Guid? currentId, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = Name.Create(name, resources, x => x.CommonTerms.MealOfTheDayType, Constants.FIFTY);
        if (nameResult.IsFailure)
            return nameResult;

        var mealOfTheDayType = await unitOfWork.MealOfTheDayTypeRepository.FirstOrDefaultAsync(new MealOfTheDayTypeByNameSpecification(nameResult.Value), cancellationToken);
        if (mealOfTheDayType != null && mealOfTheDayType.Id != currentId)
            return Result.Failure<Name>(resources.GenereteSentence(x => x.UserErrors.NameAlreadyExists, x => mealOfTheDayType.Name));

        return nameResult;
    }
}
