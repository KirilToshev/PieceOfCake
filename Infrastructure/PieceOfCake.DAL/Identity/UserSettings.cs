namespace PieceOfCake.DAL.Identity;

/// <summary>
/// What people choose for themselves.
/// </summary>
public class UserSettings
{
    /// <summary>
    /// Such as "bg". Empty when the user never chose one. Then the browser or phone decides.
    /// </summary>
    public string? Language { get; set; }
}
