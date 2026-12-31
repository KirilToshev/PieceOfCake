using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PieceOfCake.Application.AccountFeature.Services;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Accounts;
using PieceOfCake.WebApi.RateLimiting;

namespace PieceOfCake.WebApi.Controllers;

/// <summary>
/// Registering and signing in. ASP.NET Core Identity does the real work: it checks and stores passwords,
/// locks accounts, and creates the cookies and tokens.
/// </summary>
[ApiController]
[Route("api/account")]
public class AccountController(
    SignInManager<User> signInManager,
    UserManager<User> userManager,
    IOptionsMonitor<BearerTokenOptions> tokenOptions,
    IAccountService accountService,
    AccountEmails accountEmails,
    CodeLimiter codeLimiter,
    IResources resources,
    ILogger<AccountController> logger) : ControllerBase
{
    /// <summary>
    /// Creates an account and emails a code to confirm the address. Without that, the account can't sign in.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("register")]
    [EnableRateLimiting(RateLimits.Emails)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> Register (RegisterDto dto, CancellationToken cancellationToken)
    {
        // Identity only checks which characters the address has.
        if (!new EmailAddressAttribute().IsValid(dto.Email))
            return Refused(IdentityResult.Failed(userManager.ErrorDescriber.InvalidEmail(dto.Email)));

        var user = new User { UserName = dto.Email, Email = dto.Email };
        var nameResult = user.SetDisplayName(dto.DisplayName, resources);
        if (nameResult.IsFailure)
            return Problem(nameResult.Error, statusCode: StatusCodes.Status400BadRequest);

        var result = await userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
            return Refused(result);

        try
        {
            await accountEmails.SendConfirmationAsync(user, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The account exists already, so an error would be wrong. People can ask for another email.
            logger.LogError(exception, "The email to confirm a new account could not be sent.");
        }

        return NoContent();
    }

    /// <summary>
    /// Confirms an email address with the code from the email.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("confirm-email")]
    [EnableRateLimiting(RateLimits.Guessing)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> ConfirmEmail (EmailConfirmDto dto)
    {
        if (await FindUserAsync(dto.Email) is not { } user)
            return WrongCode();

        var result = await userManager.ConfirmEmailAsync(user, dto.Code ?? "");
        return result.Succeeded ? NoContent() : Refused(result);
    }

    /// <summary>
    /// Emails a new code to confirm the address. The previous code stops working.
    /// </summary>
    /// <remarks>
    /// The answer is the same when there is no such account, or when it is confirmed already.
    /// </remarks>
    [AllowAnonymous]
    [HttpPost("resend-confirmation")]
    [EnableRateLimiting(RateLimits.Emails)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public Task<ActionResult> ResendConfirmation (EmailDto dto, CancellationToken cancellationToken) =>
        SendCodeAsync(dto.Email, user => user.EmailConfirmed
            ? Task.CompletedTask
            : accountEmails.SendConfirmationAsync(user, cancellationToken));

    /// <summary>
    /// Signs in with a cookie for the web app, or a token for the mobile app.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting(RateLimits.Guessing)]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> Login (CredentialsDto credentials, bool useCookies = false)
    {
        if (await FindUserAsync(credentials.Email) is not { } user)
            return Problem(resources.UserErrors.LoginFailed, statusCode: StatusCodes.Status401Unauthorized);

        var result = await signInManager.CheckPasswordSignInAsync(user, credentials.Password ?? "", lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            var error = result.IsLockedOut ? resources.UserErrors.LoginLockedOut : resources.UserErrors.LoginFailed;
            return Problem(error, statusCode: StatusCodes.Status401Unauthorized);
        }

        // Identity can check this too, but does it before the password. That would tell strangers about the account.
        if (!user.EmailConfirmed)
            return Problem(resources.UserErrors.EmailNotConfirmed, statusCode: StatusCodes.Status403Forbidden);

        // Puts the cookie or the token in the response.
        signInManager.AuthenticationScheme = useCookies ? IdentityConstants.ApplicationScheme : IdentityConstants.BearerScheme;
        await signInManager.SignInAsync(user, isPersistent: true);
        return new EmptyResult();
    }

    /// <summary>
    /// Gives a new token for the refresh token of an earlier one, so people don't have to sign in every hour.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> Refresh (RefreshTokenDto dto)
    {
        var ticket = tokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector.Unprotect(dto.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expires || expires <= DateTimeOffset.UtcNow)
            return Unauthorized();

        // Finds nobody when the account is gone or its password has changed.
        if (await signInManager.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            return Unauthorized();

        return SignIn(await signInManager.CreateUserPrincipalAsync(user), IdentityConstants.BearerScheme);
    }

    /// <summary>
    /// Removes the login cookie. An app that signed in with a token only has to forget it.
    /// </summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> Logout ()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    /// <summary>
    /// The account of the signed-in user, with the roles and claims from when they signed in.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AccountGetDto>> Get ()
    {
        // The name and the settings are not in the cookie or token, so a change also counts on other devices, without signing in again.
        if (await userManager.GetUserAsync(User) is not { } user)
            return Unauthorized();

        return new AccountGetDto(
            user.Id,
            user.Email!,
            user.DisplayName?.Value,
            User.FindAll(ClaimTypes.Role).Select(x => x.Value),
            User.HasClaim(Claims.CanEdit, Claims.Yes),
            User.HasClaim(Claims.CanReview, Claims.Yes),
            User.HasClaim(Claims.CanManageAdmin, Claims.Yes),
            new UserSettingsDto(user.Settings.Language));
    }

    /// <summary>
    /// Changes what others see instead of the email address. Without a name, they see the address again.
    /// </summary>
    [HttpPut("display-name")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ChangeDisplayName (DisplayNameDto dto)
    {
        if (await userManager.GetUserAsync(User) is not { } user)
            return Unauthorized();

        var nameResult = user.SetDisplayName(dto.DisplayName, resources);
        if (nameResult.IsFailure)
            return Problem(nameResult.Error, statusCode: StatusCodes.Status400BadRequest);

        var result = await userManager.UpdateAsync(user);
        return result.Succeeded ? NoContent() : Refused(result);
    }

    /// <summary>
    /// Saves what the user chose for themselves. Without a language, the browser or phone decides.
    /// </summary>
    [HttpPut("settings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ChangeSettings (UserSettingsDto dto)
    {
        if (dto.Language is not null && !Languages.All.Contains(dto.Language))
        {
            var error = resources.GenereteSentence(x => x.UserErrors.LanguageNotFound, x => string.Join(", ", Languages.All));
            return Problem(error, statusCode: StatusCodes.Status400BadRequest);
        }

        if (await userManager.GetUserAsync(User) is not { } user)
            return Unauthorized();

        user.Settings.Language = dto.Language;
        var result = await userManager.UpdateAsync(user);
        return result.Succeeded ? NoContent() : Refused(result);
    }

    [HttpPut("password")]
    [EnableRateLimiting(RateLimits.Guessing)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> ChangePassword (PasswordUpdateDto dto)
    {
        if (await userManager.GetUserAsync(User) is not { } user)
            return Unauthorized();

        var result = await userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        return result.Succeeded ? NoContent() : Refused(result);
    }

    /// <summary>
    /// Emails a code to choose a new password.
    /// </summary>
    /// <remarks>
    /// The answer is the same when there is no such account.
    /// </remarks>
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimits.Emails)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public Task<ActionResult> ForgotPassword (EmailDto dto, CancellationToken cancellationToken) =>
        SendCodeAsync(dto.Email, user => accountEmails.SendPasswordResetAsync(user, cancellationToken));

    /// <summary>
    /// Sets a new password with the code from the email, for people who can't sign in anymore.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimits.Guessing)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> ResetPassword (PasswordResetDto dto)
    {
        if (await FindUserAsync(dto.Email) is not { } user)
            return WrongCode();

        var result = await userManager.ResetPasswordAsync(user, dto.Code ?? "", dto.NewPassword ?? "");
        if (!result.Succeeded)
            return Refused(result);

        // They read the email, so the address is theirs. Earlier wrong passwords don't count anymore.
        user.EmailConfirmed = true;
        user.LockoutEnd = null;
        result = await userManager.UpdateAsync(user);
        return result.Succeeded ? NoContent() : Refused(result);
    }

    /// <summary>
    /// Deletes the account for good, with the menus of the user and the dishes that nobody else uses.
    /// Administrators can't do this, so there is always one left.
    /// </summary>
    /// <remarks>
    /// Needs the password, because this can't be undone. It is a POST, because not everything passes on the body of a DELETE.
    /// </remarks>
    [HttpPost("delete")]
    [EnableRateLimiting(RateLimits.Guessing)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> Delete (AccountDeleteDto dto, CancellationToken cancellationToken)
    {
        if (await userManager.GetUserAsync(User) is not { } user)
            return Unauthorized();
        if (string.IsNullOrEmpty(dto.Password) || !await userManager.CheckPasswordAsync(user, dto.Password))
            return Refused(IdentityResult.Failed(userManager.ErrorDescriber.PasswordMismatch()));
        if (await userManager.IsInRoleAsync(user, Roles.Admin))
            return Problem(resources.UserErrors.OwnAdminAccount, statusCode: StatusCodes.Status400BadRequest);

        await accountService.DeleteMyAccountAsync(cancellationToken);
        await signInManager.SignOutAsync();
        return NoContent();
    }

    private async Task<User?> FindUserAsync (string? email) =>
        string.IsNullOrEmpty(email) ? null : await userManager.FindByEmailAsync(email);

    /// <summary>
    /// Answers the same when nobody has this address, so it doesn't tell who has an account.
    /// </summary>
    private async Task<ActionResult> SendCodeAsync (string? email, Func<User, Task> send)
    {
        var user = await FindUserAsync(email);

        // By id, because the database finds the same user for different spellings of the address.
        using var lease = codeLimiter.Ask(user?.Id.ToString() ?? userManager.NormalizeEmail(email) ?? "");
        if (!lease.IsAcquired)
        {
            Response.SetRetryAfter(lease);
            return Problem(resources.UserErrors.TooManyTries, statusCode: StatusCodes.Status429TooManyRequests);
        }

        if (user is not null)
            await send(user);
        return NoContent();
    }

    private ObjectResult WrongCode () => Refused(IdentityResult.Failed(userManager.ErrorDescriber.InvalidToken()));

    private ObjectResult Refused (IdentityResult result) =>
        Problem(result.ErrorText(), statusCode: StatusCodes.Status400BadRequest);
}
