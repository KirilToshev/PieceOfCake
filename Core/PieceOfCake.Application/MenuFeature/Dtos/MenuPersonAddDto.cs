namespace PieceOfCake.Application.MenuFeature.Dtos;

/// <summary>
/// Either the email address of a registered user, or only a name for someone without an account.
/// </summary>
public record MenuPersonAddDto(string? Email = null, string? Name = null);
