using CommunityToolkit.Mvvm.ComponentModel;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// A meal such as lunch, and whether the dish suits it.
/// </summary>
public partial class MealTypeChoice(Guid id, string name) : ObservableObject
{
    public Guid Id => id;

    public string Name => name;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}
