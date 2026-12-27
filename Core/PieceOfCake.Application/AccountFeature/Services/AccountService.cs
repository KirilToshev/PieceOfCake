using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.DishFeature.Enumerations;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.MenuFeature.Specifications;

namespace PieceOfCake.Application.AccountFeature.Services;

public class AccountService(IUnitOfWork unitOfWork, ICurrentUser currentUser) : IAccountService
{
    /// <summary>
    /// Deletes the account of the user, with their menus and the dishes that nobody else uses.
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

        // Approved dishes are for everyone, and menus of others need theirs. Those stay, without an owner.
        var ownDishes = new DishOwnedBySpecification(userId);
        var dishes = await unitOfWork.DishRepository.GetAsync(ownDishes, cancellationToken);
        var usedByOthers = await unitOfWork.DishRepository.GetAsync(
            ownDishes.And(new DishInMenuOfOthersSpecification(userId)), cancellationToken);
        foreach (var dish in dishes.Except(usedByOthers).Where(x => x.DishState.State != DishState.Active))
            unitOfWork.DishRepository.Delete(dish);

        await unitOfWork.UserRepository.DeleteAsync(userId, cancellationToken);
        await unitOfWork.SaveAsync(cancellationToken);
    }
}
