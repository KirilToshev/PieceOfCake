namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// What someone sees of a menu before they accept the invitation to it.
/// </summary>
public record InvitationGetDto
{
    public required MenuTitleDto Menu { get; init; }

    /// <summary>
    /// The name that has the place now, and makes room for the user. Empty for a free place.
    /// </summary>
    public required string? PersonName { get; init; }

    /// <summary>
    /// The user already has a place, so the invitation is for someone else.
    /// </summary>
    public required bool IsInMenu { get; init; }
}
