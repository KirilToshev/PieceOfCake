using PieceOfCake.Client.Common;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// A place in a menu, for its owner.
/// </summary>
/// <param name="Name">Who eats there, or that it is free.</param>
/// <param name="Removal">Empty for a free place.</param>
/// <param name="CanInvite">Someone can take this place with a link. Not when it belongs to a user.</param>
/// <param name="Invitation">Empty when nobody is invited.</param>
/// <param name="NewPerson">Only for a free place without an invitation, because an invited person can still take theirs.</param>
public record MenuPlace(
    ushort Number, string Name, DeleteViewModel? Removal, bool CanInvite, MenuPlaceInvitation? Invitation, NewPersonViewModel? NewPerson);

/// <param name="Until">The last day that the link works.</param>
/// <param name="Link">Empty after the page is loaded again, because the API only shows it once.</param>
public record MenuPlaceInvitation(string Until, string? Link, DeleteViewModel Cancellation);
