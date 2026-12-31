using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.AccountFeature;

public record CredentialsDto(string Email, string Password);

/// <param name="DisplayName">What others see instead of the email address. Optional.</param>
public record RegisterDto(string Email, string Password, string? DisplayName = null);

/// <param name="DisplayName">What others see instead of the email address. Leaving it out removes the name.</param>
public record DisplayNameDto(string? DisplayName);

public record RefreshTokenDto(string RefreshToken);

public record EmailDto(string Email);

public record EmailConfirmDto(string Email, string Code);

public record PasswordResetDto(string Email, string Code, string NewPassword);

public record PasswordUpdateDto(string CurrentPassword, string NewPassword);

public record AccountDeleteDto(string Password);

/// <param name="DisplayName">What others see instead of the email address. Empty when the user never chose one.</param>
/// <param name="CanEdit">May change and delete what everyone shares, such as products. The apps only show those buttons then.</param>
/// <param name="CanReview">May approve and reject dishes.</param>
/// <param name="CanManageAdmin">May take the admin role away from others, and choose who else can.</param>
public record AccountGetDto(
    Guid Id, string Email, string? DisplayName, IEnumerable<string> Roles, bool CanEdit, bool CanReview, bool CanManageAdmin, UserSettingsDto Settings);

/// <summary>
/// What people choose for themselves.
/// </summary>
/// <param name="Language">One of the <see cref="Languages"/>. Without one, the browser or phone decides.</param>
public record UserSettingsDto(string? Language);

public record UserGetDto(Guid Id, string Email);

/// <summary>
/// What other users see of someone.
/// </summary>
/// <param name="Name">The display name, or the email address of someone without one.</param>
public record UserNameDto(Guid Id, string Name);

/// <param name="Claims">Only those given to the user directly. Administrators have all of them through their role, except "canManageAdmin".</param>
public record UserAccessGetDto(Guid Id, string Email, bool IsAdmin, IReadOnlyCollection<string> Claims);

/// <param name="HasMore">There are more users than these. A longer text finds fewer.</param>
public record UserListGetDto(IReadOnlyCollection<UserAccessGetDto> Users, bool HasMore);
