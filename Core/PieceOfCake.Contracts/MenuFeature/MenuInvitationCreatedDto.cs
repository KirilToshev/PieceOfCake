namespace PieceOfCake.Contracts.MenuFeature;

/// <param name="Code">For the link /invitation/{code} of the web app. This is the only time that the API shows it.</param>
public record MenuInvitationCreatedDto(string Code, DateTimeOffset ExpiresAt);
