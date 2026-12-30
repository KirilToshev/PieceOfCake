using PieceOfCake.Client.Accounts;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// What people need to recognize a menu, in their language.
/// </summary>
/// <param name="Title">Its name, or the period when it has none.</param>
/// <param name="Period">Empty when it is the title already.</param>
/// <param name="OtherOwner">The email address of the owner. Empty when that is the user.</param>
public record MenuOverview(Guid Id, string Title, string? Period, string? OtherOwner, int NumberOfPeople, string MealTypes)
{
    internal static MenuOverview Create(MenuGetDto menu, Session session)
    {
        var period = MenuDates.Period(menu.StartDate, menu.EndDate);
        return new(
            menu.Id,
            menu.Name ?? period,
            menu.Name is null ? null : period,
            menu.OwnerEmail == session.User?.Email ? null : menu.OwnerEmail,
            menu.NumberOfPeople,
            string.Join(", ", menu.MealOfTheDayTypes.Select(x => x.Name)));
    }
}
