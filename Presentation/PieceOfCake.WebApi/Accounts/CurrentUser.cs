using System.Security.Claims;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Accounts;

/// <summary>
/// Reads the user from the cookie or token of the request.
/// </summary>
public class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal User =>
        httpContextAccessor.HttpContext?.User ?? throw new InvalidOperationException("There is no request.");

    public Guid Id => Guid.Parse(
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Nobody is signed in."));

    public bool IsAdmin => User.IsInRole(Roles.Admin);

    public bool CanEdit => User.HasClaim(Claims.CanEdit, Claims.Yes);

    public bool CanReview => User.HasClaim(Claims.CanReview, Claims.Yes);
}
