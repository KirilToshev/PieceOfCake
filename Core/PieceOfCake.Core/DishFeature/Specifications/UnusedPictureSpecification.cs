using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Specifications;

/// <summary>
/// What this user uploaded, but didn't save with a dish.
/// </summary>
public class UnusedPictureSpecification(Guid uploaderId) : Specification<DishPicture>
{
    public override Expression<Func<DishPicture, bool>> ToExpression () =>
        picture => picture.DishId == null && picture.UploaderId == uploaderId;
}
