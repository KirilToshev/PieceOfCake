using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

/// <summary>
/// Who has the claim "canEdit", "canReview" or "canManageAdmin". A change counts from the next sign-in or refresh of a user,
/// because the claims are part of the cookie and the token.
/// Administrators have the first two through their role, so they are only in those lists when someone also gave it to them.
/// Only those with "canManageAdmin" can give and take away that one.
/// </summary>
[ApiController]
[Route("api/claims/{claim}/users")]
[Authorize(Policies.ManageUsers)]
public class ClaimsController(
    UserManager<User> userManager,
    IAuthorizationService authorizationService,
    IResources resources) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<UserGetDto>>> GetAll (string claim)
    {
        if (Find(claim) is not { } known)
            return Missing(resources.UserErrors.IdNotFound, claim);

        var users = await userManager.GetUsersForClaimAsync(known);
        return users.Select(x => new UserGetDto(x.Id, x.Email!)).OrderBy(x => x.Email).ToArray();
    }

    /// <summary>
    /// Gives the claim to someone who already has an account.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Give (string claim, EmailDto dto)
    {
        if (Find(claim) is not { } known)
            return Missing(resources.UserErrors.IdNotFound, claim);
        if (!await CanChangeAsync(known))
            return Forbid();
        if (await userManager.FindByEmailAsync(dto.Email) is not { } user)
            return Missing(resources.UserErrors.EmailNotFound, dto.Email);

        var claims = await userManager.GetClaimsAsync(user);
        return claims.Any(x => x.Type == known.Type && x.Value == known.Value)
            ? NoContent()
            : Answer(await userManager.AddClaimAsync(user, known));
    }

    /// <summary>
    /// Takes the claim away. An administrator still has "canEdit" and "canReview" through their role.
    /// Nobody can take away their own "canManageAdmin", so there is always someone left who has it.
    /// </summary>
    [HttpDelete("{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> TakeAway (string claim, Guid userId)
    {
        if (Find(claim) is not { } known)
            return Missing(resources.UserErrors.IdNotFound, claim);
        if (!await CanChangeAsync(known))
            return Forbid();
        if (await userManager.FindByIdAsync(userId.ToString()) is not { } user)
            return Missing(resources.UserErrors.IdNotFound, userId);
        if (known.Type == Claims.CanManageAdmin && userManager.GetUserId(User) == userId.ToString())
            return Problem(resources.UserErrors.OwnManageAdmin, statusCode: StatusCodes.Status400BadRequest);

        // Does nothing when the user doesn't have it.
        return Answer(await userManager.RemoveClaimAsync(user, known));
    }

    /// <summary>
    /// Only the claims that the app knows. The name comes from our own list, because the policies compare it exactly.
    /// </summary>
    private static Claim? Find (string claim) =>
        Claims.All.FirstOrDefault(x => x.Equals(claim, StringComparison.OrdinalIgnoreCase)) is { } name
            ? new Claim(name, Claims.Yes)
            : null;

    /// <summary>
    /// The other claims only need the policy of this controller.
    /// </summary>
    private async Task<bool> CanChangeAsync (Claim claim) =>
        claim.Type != Claims.CanManageAdmin || (await authorizationService.AuthorizeAsync(User, Policies.ManageAdmins)).Succeeded;

    private ObjectResult Missing (string message, object value) =>
        Problem(string.Format(message, value), statusCode: StatusCodes.Status404NotFound);

    private ActionResult Answer (IdentityResult result) =>
        result.Succeeded ? NoContent() : Problem(result.ErrorText(), statusCode: StatusCodes.Status400BadRequest);
}
