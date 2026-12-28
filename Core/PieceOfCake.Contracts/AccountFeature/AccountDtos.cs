namespace PieceOfCake.Contracts.AccountFeature;

public record CredentialsDto(string Email, string Password);

public record RefreshTokenDto(string RefreshToken);

public record EmailDto(string Email);

public record EmailConfirmDto(string Email, string Code);

public record PasswordResetDto(string Email, string Code, string NewPassword);

public record PasswordUpdateDto(string CurrentPassword, string NewPassword);

public record AccountDeleteDto(string Password);

/// <param name="CanEdit">May change and delete what everyone shares, such as products. The apps only show those buttons then.</param>
public record AccountGetDto(Guid Id, string Email, IEnumerable<string> Roles, bool CanEdit);

public record UserGetDto(Guid Id, string Email);
