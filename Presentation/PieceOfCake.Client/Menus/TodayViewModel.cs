using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// The first page: what the user eats today, from all menus they are in.
/// </summary>
public partial class TodayViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    /// <summary>
    /// With the date, so people notice when the page is still open from yesterday.
    /// </summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>
    /// The user's own menus come first. Empty when nothing is planned for the user today.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<TodayMenu> Menus { get; private set; } = [];

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        // The date of the user, because it can already be tomorrow for the server.
        var today = DateOnly.FromDateTime(DateTime.Now);
        Title = texts["Today", MenuDates.Day(today)];

        // "O" is the same in every language. Some count the years differently.
        var result = await api.GetAsync<MenuMealsGetDto[]>($"api/meals?date={today:O}", cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsSuccess)
            Menus =
            [
                .. result.Value.OrderBy(x => x.Menu.StartDate).ThenBy(x => x.Menu.EndDate)
                    .Select(ToMenu).OrderBy(x => x.OtherOwner is not null)
            ];
    }

    private TodayMenu ToMenu(MenuMealsGetDto item) => new(
        item.Menu.Id,
        item.Menu.Name ?? MenuDates.Period(item.Menu.StartDate, item.Menu.EndDate),
        item.Menu.OwnerEmail == session.User?.Email ? null : item.Menu.OwnerEmail,
        [.. item.Meals.Select(x => new MenuMeal(x.MealOfTheDayType.Name, [new MenuDish(x.Dish.Id, x.Dish.Name, People: null)]))]);
}
