using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Accounts;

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
    IResources resources) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Register (CredentialsDto credentials)
    {
        // Identity only checks which characters the address has.
        if (!new EmailAddressAttribute().IsValid(credentials.Email))
            return Refused(IdentityResult.Failed(userManager.ErrorDescriber.InvalidEmail(credentials.Email)));

        var user = new User { UserName = credentials.Email, Email = credentials.Email };
        var result = await userManager.CreateAsync(user, credentials.Password);
        return result.Succeeded ? NoContent() : Refused(result);
    }

    /// <summary>
    /// Signs in with a cookie for the web app, or a token for the mobile app.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> Login (CredentialsDto credentials, bool useCookies = false)
    {
        signInManager.AuthenticationScheme = useCookies ? IdentityConstants.ApplicationScheme : IdentityConstants.BearerScheme;

        var result = await signInManager.PasswordSignInAsync(
            credentials.Email, credentials.Password, isPersistent: true, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            var error = result.IsLockedOut ? resources.UserErrors.LoginLockedOut : resources.UserErrors.LoginFailed;
            return Problem(error, statusCode: StatusCodes.Status401Unauthorized);
        }

        // Signing in has already put the cookie or the token in the response.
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
    /// The account of the signed-in user, with the roles from when they signed in.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<AccountGetDto> Get () =>
        new AccountGetDto(
            Guid.Parse(userManager.GetUserId(User)!),
            User.FindFirstValue(ClaimTypes.Email)!,
            User.FindAll(ClaimTypes.Role).Select(x => x.Value));

    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ChangePassword (PasswordUpdateDto dto)
    {
        if (await userManager.GetUserAsync(User) is not { } user)
            return Unauthorized();

        var result = await userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        return result.Succeeded ? NoContent() : Refused(result);
    }

    private ObjectResult Refused (IdentityResult result) =>
        Problem(result.ErrorText(), statusCode: StatusCodes.Status400BadRequest);
}
