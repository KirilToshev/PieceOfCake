namespace PieceOfCake.Client.Menus;

/// <param name="Introduction">Who invites the user.</param>
/// <param name="Title">The name of the menu, or its period when it has none.</param>
/// <param name="Period">Empty when it is the title already.</param>
/// <param name="PersonName">Whose place the user takes. Empty for a free place.</param>
/// <param name="IsInMenu">The user has a place already, so they can't join again.</param>
public record InvitationOverview(Guid MenuId, string Introduction, string Title, string? Period, string? PersonName, bool IsInMenu);
