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

    private bool IsReviewer => IsAdmin || CanReview;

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
    /// Reviewers only see a private dish while it waits for approval.
    /// People can also see the private dishes in the menus they eat from, which isn't checked here.
    /// </summary>
    bool CanSee (Dish dish) => dish.Visibility == Visibility.Public || CanChange(dish) || CanReviewNow(dish);

    /// <summary>
    /// Nobody else decides that a private recipe goes to the library.
    /// </summary>
    bool CanAskForApproval (Dish dish) => IsAdmin || IsOwner(dish);

    bool CanApprove (Dish dish) => IsReviewer && dish.Review.IsWaiting;

    /// <summary>
    /// Also a public dish, to take back a mistake.
    /// </summary>
    bool CanReject (Dish dish) => CanReviewNow(dish) && dish.CanBeRejected;

    /// <summary>
    /// Others who can see the dish don't learn whether and why it was rejected.
    /// </summary>
    bool CanSeeReview (Dish dish) => CanAskForApproval(dish) || CanReviewNow(dish);

    /// <summary>
    /// Only for reviewers, because a name can be an email address.
    /// </summary>
    bool CanSeeReviewer => IsReviewer;

    /// <summary>
    /// We trust editors with public dishes, also with their own, and administrators with every dish.
    /// So their changes need no new review.
    /// </summary>
    bool KeepsReview (Dish dish) => IsAdmin || (CanEdit && dish.Visibility == Visibility.Public);

    private bool CanReviewNow (Dish dish) => IsReviewer && (dish.Visibility == Visibility.Public || dish.Review.IsWaiting);

    /// <summary>
    /// Menus are private, so <see cref="CanEdit"/> doesn't count here.
    /// </summary>
    bool CanChange (Menu menu) => IsAdmin || IsOwner(menu);

    /// <summary>
    /// Something without an owner belongs to nobody, also not to an administrator.
    /// </summary>
    bool IsOwner (IOwned item) => item.OwnerId == Id;
}
