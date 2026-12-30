using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

/// <summary>
/// Everyone who has an account. <see cref="ClaimsController"/> and <see cref="RolesController"/> change what they may do.
/// </summary>
[ApiController]
[Route("api/users")]
[Authorize(Policies.ManageUsers)]
public class UsersController(UserDirectory users) : ControllerBase
{
    private const int MaxUsers = 50;

    /// <summary>
    /// The users with this text in their email address, or all of them. Not more than 50, and those who may do more than others come first.
    /// </summary>
    [HttpGet]
    public async Task<UserListGetDto> Find (string? text, CancellationToken cancellationToken)
    {
        // One more, to know whether there are others.
        var found = await users.FindAsync(text, MaxUsers + 1, cancellationToken);
        return new UserListGetDto(
            [.. found.Take(MaxUsers).Select(x => new UserAccessGetDto(x.Id, x.Email, x.IsAdmin, x.Claims))],
            HasMore: found.Count > MaxUsers);
    }
}
