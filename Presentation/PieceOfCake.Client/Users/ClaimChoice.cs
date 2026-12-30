using CommunityToolkit.Mvvm.ComponentModel;

namespace PieceOfCake.Client.Users;

/// <summary>
/// Something a user may do, such as editing, and whether an administrator allows it.
/// </summary>
/// <param name="name">What the API calls it.</param>
/// <param name="label">For people, in their language.</param>
public partial class ClaimChoice(string name, string label, bool isGiven) : ObservableObject
{
    public string Name => name;

    public string Label => label;

    [ObservableProperty]
    public partial bool IsGiven { get; set; } = isGiven;

    /// <summary>
    /// What the API has.
    /// </summary>
    internal bool IsGivenInApi { get; set; } = isGiven;
}
