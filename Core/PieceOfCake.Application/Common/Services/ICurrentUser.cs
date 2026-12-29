using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;
using PieceOfCake.Core.MenuFeature.Entities;

namespace PieceOfCake.Application.Common.Services;

/// <summary>
/// The user who is calling. The Web API reads this from the login.
/// </summary>
public interface ICurrentUser
{
    Guid Id { get; }

    bool IsAdmin { get; }

    /// <summary>
    /// Has the claim to change what everyone shares. Administrators have it too.
    /// </summary>
    bool CanEdit { get; }

    /// <summary>
    /// <see cref="CanEdit"/> only counts for what everyone shares, and private dishes aren't shared.
    /// </summary>
    bool CanChange (Dish dish) => IsAdmin || IsOwner(dish) || (CanEdit && dish.Visibility == DishVisibility.Public);

    /// <summary>
    /// Menus are private, so <see cref="CanEdit"/> doesn't count here.
    /// </summary>
    bool CanChange (Menu menu) => IsAdmin || IsOwner(menu);

    private bool IsOwner (IOwned item) => item.OwnerId == Id;
}
