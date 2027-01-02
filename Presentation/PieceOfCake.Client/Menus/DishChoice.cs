using CommunityToolkit.Mvvm.ComponentModel;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// Whether a dish stays in the menu at the next shuffle. All its meals share one, because people select a dish and not a meal.
/// </summary>
public partial class DishChoice(Guid id) : ObservableObject
{
    public Guid Id => id;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
