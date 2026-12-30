namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// An invitation that nobody has accepted yet. The link itself can't be shown again.
/// </summary>
public record MenuInvitationGetDto(ushort Place, DateTimeOffset ExpiresAt);
