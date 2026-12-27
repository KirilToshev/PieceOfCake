using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.MenuFeature.Entities;

namespace PieceOfCake.Core.MenuFeature.Specifications;

public class MenuOnDateSpecification(DateOnly date) : Specification<Menu>
{
    public override Expression<Func<Menu, bool>> ToExpression () =>
        menu => menu.Duration.StartDate <= date && menu.Duration.EndDate >= date;
}
