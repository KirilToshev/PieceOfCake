using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;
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
    /// Has the claim to approve and reject dishes. Administrators have it too.
    /// </summary>
    bool CanReview { get; }

    /// <summary>
    /// Whoever looks after the library also sees the private products of others.
    /// </summary>
    bool CanSeePrivateProducts => IsAdmin || CanEdit || CanReview;

    bool CanSee (Product product) => product.Visibility == Visibility.Public || IsOwner(product) || CanSeePrivateProducts;

    /// <summary>
    /// The owner can't change a public product, because others use it in their dishes.
    /// Unlike for dishes, <see cref="CanEdit"/> also counts for private ones.
    /// </summary>
    bool CanChange (Product product) => IsAdmin || CanEdit || (IsOwner(product) && product.Visibility == Visibility.Private);

    /// <summary>
    /// <see cref="CanEdit"/> only counts for what everyone shares, and private dishes aren't shared.
    /// </summary>
    bool CanChange (Dish dish) => IsAdmin || IsOwner(dish) || (CanEdit && dish.Visibility == Visibility.Public);

    /// <summary>
    /// Menus are private, so <see cref="CanEdit"/> doesn't count here.
    /// </summary>
    bool CanChange (Menu menu) => IsAdmin || IsOwner(menu);

    private bool IsOwner (IOwned item) => item.OwnerId == Id;
}
