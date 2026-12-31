using CommunityToolkit.Mvvm.ComponentModel;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// The field of a free place, where the owner of a menu types who to add.
/// </summary>
public partial class NewPersonViewModel : ObservableObject
{
    /// <summary>
    /// A name, or the email address of someone with an account.
    /// </summary>
    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; internal set; }
}
