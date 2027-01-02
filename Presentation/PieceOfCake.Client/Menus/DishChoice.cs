using CommunityToolkit.Mvvm.ComponentModel;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// Whether a dish stays on a day at the next shuffle. All its meals of that day share one.
/// </summary>
public partial class DishChoice(DateOnly date, Guid dishId) : ObservableObject
{
    public DateOnly Date => date;

    public Guid DishId => dishId;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
