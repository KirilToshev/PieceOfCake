using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Specifications;
using PieceOfCake.Core.MenuFeature.Specifications;

namespace PieceOfCake.Application.AccountFeature.Services;

public class AccountService(IResources resources, IUnitOfWork unitOfWork, ICurrentUser currentUser) : IAccountService
{
    /// <summary>
    /// Deletes the account of the user, with their menus and their private dishes and products.
    /// Everything is saved at once, so it either all happens or nothing does.
    /// </summary>
    public async Task DeleteMyAccountAsync (CancellationToken cancellationToken)
    {
        var userId = currentUser.Id;

        var menus = await unitOfWork.MenuRepository.GetAsync(
            new MenuOwnedBySpecification(userId).Or(new MenuWithPersonSpecification(userId)), cancellationToken);
        foreach (var menu in menus)
        {
            if (menu.OwnerId == userId)
            {
                unitOfWork.MenuRepository.Delete(menu);
                continue;
            }

            menu.RemovePerson(menu.People.Single(x => x.UserId == userId).Place);
            unitOfWork.MenuRepository.Update(menu);
        }

        // Public dishes are for everyone, and menus of others need theirs. Those stay, without an owner.
        var privateDishes = new DishOwnedBySpecification(userId).And(new DishIsPrivateSpecification());
        var dishes = await unitOfWork.DishRepository.GetAsync(privateDishes, cancellationToken);
        var usedByOthers = await unitOfWork.DishRepository.GetAsync(
            privateDishes.And(new DishInMenuOfOthersSpecification(userId)), cancellationToken);
        foreach (var dish in dishes.Except(usedByOthers))
            unitOfWork.DishRepository.Delete(dish);

        // Nobody is left who wants to share these. An administrator can still ask for it again.
        foreach (var dish in usedByOthers.Where(x => x.Review.IsWaiting))
        {
            dish.WithdrawFromApproval(resources);
            unitOfWork.DishRepository.Update(dish);
        }

        foreach (var dish in await unitOfWork.DishRepository.GetAsync(new DishReviewedBySpecification(userId), cancellationToken))
        {
            dish.Review.RemoveReviewer();
            unitOfWork.DishRepository.Update(dish);
        }

        // The pictures in the dishes that stay do too.
        foreach (var picture in await unitOfWork.DishPictureRepository.GetAsync(new UnusedPictureSpecification(userId), cancellationToken))
            unitOfWork.DishPictureRepository.Delete(picture);

        // Private products are only in private dishes of the same owner. The dishes that stay keep theirs.
        var privateProducts = await unitOfWork.ProductRepository.GetAsync(
            new ProductOwnedBySpecification(userId).And(new ProductIsPrivateSpecification()), cancellationToken);
        foreach (var product in privateProducts.Except(usedByOthers.SelectMany(x => x.Ingredients).Select(x => x.Product)))
            unitOfWork.ProductRepository.Delete(product);

        await unitOfWork.UserRepository.DeleteAsync(userId, cancellationToken);
        await unitOfWork.SaveAsync(cancellationToken);
    }
}
