using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Specifications;

namespace PieceOfCake.Core.IngredientFeature.Entities;

public class MeasureUnit : GuidEntity, INamed
{
    protected MeasureUnit ()
    {

    }

    private MeasureUnit (Name name)
    {
        Name = name;
    }

    public Name Name { get; private set; }

    public static async Task<Result<MeasureUnit>> CreateAsync (string? name, IResources i18n, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = await ValidateNameAsync(name, null, i18n, unitOfWork, cancellationToken);
        return nameResult.Map(validName => new MeasureUnit(validName));
    }

    public virtual async Task<Result<MeasureUnit>> UpdateAsync (string? name, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = await ValidateNameAsync(name, Id, resources, unitOfWork, cancellationToken);
        if (nameResult.IsFailure)
            return nameResult.ConvertFailure<MeasureUnit>();

        Name = nameResult.Value;
        return Result.Success(this);
    }

    /// <param name="currentId">The entity being renamed, which may keep its own name. Null when creating.</param>
    private static async Task<Result<Name>> ValidateNameAsync (string? name, Guid? currentId, IResources resources, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var nameResult = Name.Create(name, resources, x => x.CommonTerms.MeasureUnit, Constants.FIFTY);
        if (nameResult.IsFailure)
            return nameResult;

        var measureUnit = await unitOfWork.MeasureUnitRepository.FirstOrDefaultAsync(new MeasureUnitByNameSpecification(nameResult.Value), cancellationToken);
        if (measureUnit != null && measureUnit.Id != currentId)
            return Result.Failure<Name>(resources.GenereteSentence(x => x.UserErrors.NameAlreadyExists, x => measureUnit.Name));

        return nameResult;
    }
}
