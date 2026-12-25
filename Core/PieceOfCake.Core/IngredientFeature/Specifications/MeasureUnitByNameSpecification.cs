using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.IngredientFeature.Specifications;

public class MeasureUnitByNameSpecification(Name name) : Specification<MeasureUnit>
{
    public override Expression<Func<MeasureUnit, bool>> ToExpression () =>
        measureUnit => measureUnit.Name.Equals(name);
}
