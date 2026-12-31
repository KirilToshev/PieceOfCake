using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Specifications;
using PieceOfCake.Core.MenuFeature.Specifications;

namespace PieceOfCake.Application.AccountFeature.Services;

public class AccountService(IUnitOfWork unitOfWork, ICurrentUser currentUser) : IAccountService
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

        // Private products are only in private dishes of the same owner. The dishes that stay keep theirs.
        var privateProducts = await unitOfWork.ProductRepository.GetAsync(
            new ProductOwnedBySpecification(userId).And(new ProductIsPrivateSpecification()), cancellationToken);
        foreach (var product in privateProducts.Except(usedByOthers.SelectMany(x => x.Ingredients).Select(x => x.Product)))
            unitOfWork.ProductRepository.Delete(product);

        await unitOfWork.UserRepository.DeleteAsync(userId, cancellationToken);
        await unitOfWork.SaveAsync(cancellationToken);
    }
}
