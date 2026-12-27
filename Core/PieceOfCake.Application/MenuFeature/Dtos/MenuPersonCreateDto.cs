namespace PieceOfCake.Application.MenuFeature.Dtos;

/// <summary>
/// Either a registered user, or only a name for someone without an account.
/// </summary>
public record MenuPersonCreateDto(Guid? UserId = null, string? Name = null);
