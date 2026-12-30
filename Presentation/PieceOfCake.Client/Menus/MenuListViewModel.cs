using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// The user's own menus and the ones they eat from, the newest period first.
/// </summary>
public partial class MenuListViewModel(ApiClient api, Session session) : ObservableObject
{
    [ObservableProperty]
    public partial IReadOnlyList<MenuOverview> Menus { get; private set; } = [];

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<MenuGetDto[]>("api/menus", cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsSuccess)
            Menus =
            [
                .. result.Value.OrderByDescending(x => x.StartDate).ThenByDescending(x => x.EndDate)
                    .Select(x => MenuOverview.Create(x, session))
            ];
    }
}
