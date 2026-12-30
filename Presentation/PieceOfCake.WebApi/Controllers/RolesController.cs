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
/// Who has a role. The only one is "admin". A change counts from the next sign-in or refresh of a user,
/// because the roles are part of the cookie and the token.
/// </summary>
[ApiController]
[Route("api/roles/{role}/users")]
[Authorize(Policies.ManageUsers)]
public class RolesController(
    UserManager<User> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IResources resources) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<UserGetDto>>> GetAll (string role)
    {
        if (!await roleManager.RoleExistsAsync(role))
            return Missing(resources.UserErrors.IdNotFound, role);

        var users = await userManager.GetUsersInRoleAsync(role);
        return users.Select(x => new UserGetDto(x.Id, x.Email!)).OrderBy(x => x.Email).ToArray();
    }

    /// <summary>
    /// Gives the role to someone who already has an account. Every administrator can do this, but not everyone can take it away again.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Give (string role, EmailDto dto)
    {
        if (!await roleManager.RoleExistsAsync(role))
            return Missing(resources.UserErrors.IdNotFound, role);
        if (await userManager.FindByEmailAsync(dto.Email) is not { } user)
            return Missing(resources.UserErrors.EmailNotFound, dto.Email);

        return await userManager.IsInRoleAsync(user, role)
            ? NoContent()
            : Answer(await userManager.AddToRoleAsync(user, role));
    }

    /// <summary>
    /// Takes the role away, and the claim "canManageAdmin", because that means nothing without the role. Only for administrators with that claim.
    /// Nobody can do this to themselves, so there is always one left.
    /// </summary>
    [HttpDelete("{userId:guid}")]
    [Authorize(Policies.ManageAdmins)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> TakeAway (string role, Guid userId)
    {
        if (!await roleManager.RoleExistsAsync(role))
            return Missing(resources.UserErrors.IdNotFound, role);
        if (await userManager.FindByIdAsync(userId.ToString()) is not { } user)
            return Missing(resources.UserErrors.IdNotFound, userId);
        if (role.Equals(Roles.Admin, StringComparison.OrdinalIgnoreCase) && userManager.GetUserId(User) == userId.ToString())
            return Problem(resources.UserErrors.OwnAdminRole, statusCode: StatusCodes.Status400BadRequest);

        // Otherwise they would get it back unnoticed, when someone gives them the role again. Does nothing when the user doesn't have it.
        var result = await userManager.RemoveClaimAsync(user, new Claim(Claims.CanManageAdmin, Claims.Yes));
        if (result.Succeeded && await userManager.IsInRoleAsync(user, role))
            result = await userManager.RemoveFromRoleAsync(user, role);
        return Answer(result);
    }

    private ObjectResult Missing (string message, object value) =>
        Problem(string.Format(message, value), statusCode: StatusCodes.Status404NotFound);

    private ActionResult Answer (IdentityResult result) =>
        result.Succeeded ? NoContent() : Problem(result.ErrorText(), statusCode: StatusCodes.Status400BadRequest);
}
