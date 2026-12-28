using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

public partial class DishListViewModel(ApiClient api) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Dishes))]
    private partial IReadOnlyList<DishDto> AllDishes { get; set; } = [];

    /// <summary>
    /// Only shows the dishes with this text in their name.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Dishes))]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public IReadOnlyList<DishDto> Dishes =>
        [.. AllDishes.Where(x => x.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<DishDto[]>("api/dishes", cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsSuccess)
            AllDishes = [.. result.Value.OrderBy(x => x.Name, StringComparer.CurrentCulture)];
    }
}
