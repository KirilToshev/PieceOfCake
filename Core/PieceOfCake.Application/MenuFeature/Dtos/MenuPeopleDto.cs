namespace PieceOfCake.Application.MenuFeature.Dtos;

/// <summary>
/// The people to link to a menu, or to unlink from it.
/// </summary>
public record MenuPeopleDto(IReadOnlyCollection<string> Emails);
