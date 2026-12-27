using Microsoft.AspNetCore.Identity;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Accounts;

/// <summary>
/// Translates the messages people can get when they register, use a code from an email or change their password.
/// The email address is also the user name, so both have the same messages.
/// </summary>
public class AccountErrors(IResources resources) : IdentityErrorDescriber
{
    public override IdentityError InvalidEmail (string? email) =>
        Error(nameof(InvalidEmail), resources.UserErrors.EmailIsInvalid, email);

    public override IdentityError InvalidUserName (string? userName) => InvalidEmail(userName);

    public override IdentityError DuplicateEmail (string email) =>
        Error(nameof(DuplicateEmail), resources.UserErrors.EmailAlreadyExists, email);

    public override IdentityError DuplicateUserName (string userName) => DuplicateEmail(userName);

    public override IdentityError PasswordTooShort (int length) =>
        Error(nameof(PasswordTooShort), resources.UserErrors.PasswordTooShort, length);

    public override IdentityError PasswordRequiresDigit () =>
        Error(nameof(PasswordRequiresDigit), resources.UserErrors.PasswordRequiresDigit);

    public override IdentityError PasswordRequiresLower () =>
        Error(nameof(PasswordRequiresLower), resources.UserErrors.PasswordRequiresLower);

    public override IdentityError PasswordRequiresUpper () =>
        Error(nameof(PasswordRequiresUpper), resources.UserErrors.PasswordRequiresUpper);

    public override IdentityError PasswordRequiresNonAlphanumeric () =>
        Error(nameof(PasswordRequiresNonAlphanumeric), resources.UserErrors.PasswordRequiresSymbol);

    public override IdentityError PasswordMismatch () =>
        Error(nameof(PasswordMismatch), resources.UserErrors.PasswordIsWrong);

    public override IdentityError InvalidToken () =>
        Error(nameof(InvalidToken), resources.UserErrors.CodeIsWrong);

    private static IdentityError Error (string code, string message, params object?[] values) =>
        new() { Code = code, Description = string.Format(message, values) };
}
