using CommunityToolkit.Mvvm.ComponentModel;

namespace PieceOfCake.Client.Common;

/// <summary>
/// A meal such as lunch, and whether it is chosen for a dish or a menu.
/// </summary>
public partial class MealTypeChoice(Guid id, string name) : ObservableObject
{
    public Guid Id => id;

    public string Name => name;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}
