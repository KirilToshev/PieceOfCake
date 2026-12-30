using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.AccountFeature;

public record CredentialsDto(string Email, string Password);

public record RefreshTokenDto(string RefreshToken);

public record EmailDto(string Email);

public record EmailConfirmDto(string Email, string Code);

public record PasswordResetDto(string Email, string Code, string NewPassword);

public record PasswordUpdateDto(string CurrentPassword, string NewPassword);

public record AccountDeleteDto(string Password);

/// <param name="CanEdit">May change and delete what everyone shares, such as products. The apps only show those buttons then.</param>
/// <param name="CanManageAdmin">May take the admin role away from others, and choose who else can.</param>
public record AccountGetDto(
    Guid Id, string Email, IEnumerable<string> Roles, bool CanEdit, bool CanManageAdmin, UserSettingsDto Settings);

/// <summary>
/// What people choose for themselves.
/// </summary>
/// <param name="Language">One of the <see cref="Languages"/>. Without one, the browser or phone decides.</param>
public record UserSettingsDto(string? Language);

public record UserGetDto(Guid Id, string Email);

/// <param name="Claims">Only those given to the user directly. Administrators have all of them through their role, except "canManageAdmin".</param>
public record UserAccessGetDto(Guid Id, string Email, bool IsAdmin, IReadOnlyCollection<string> Claims);

/// <param name="HasMore">There are more users than these. A longer text finds fewer.</param>
public record UserListGetDto(IReadOnlyCollection<UserAccessGetDto> Users, bool HasMore);
