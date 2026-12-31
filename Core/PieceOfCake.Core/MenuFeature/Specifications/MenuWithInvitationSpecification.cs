using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;

namespace PieceOfCake.Core.MenuFeature.Specifications;

/// <summary>
/// Also finds an invitation that has expired.
/// </summary>
public class MenuWithInvitationSpecification(string code) : Specification<Menu>
{
    private readonly string _codeHash = MenuInvitation.Hash(code);

    public override Expression<Func<Menu, bool>> ToExpression () =>
        menu => menu.Invitations.Any(invitation => invitation.CodeHash == _codeHash);
}
