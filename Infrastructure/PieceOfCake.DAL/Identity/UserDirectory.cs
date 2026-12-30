using Microsoft.EntityFrameworkCore;

namespace PieceOfCake.DAL.Identity;

/// <summary>
/// Finds accounts with what they may do. Only for administrators, because nobody else may browse the users.
/// </summary>
public class UserDirectory(PocDbContext context)
{
    /// <summary>
    /// Administrators and people with a claim come first, so it is easy to see who may do more than others.
    /// </summary>
    /// <param name="text">A part of the email address. Without it, everyone is in the answer.</param>
    public async Task<IReadOnlyList<UserAccess>> FindAsync (string? text, int maxResults, CancellationToken cancellationToken)
    {
        var admins = context.UserRoles.Where(x => context.Roles.Any(role => role.Id == x.RoleId && role.Name == Roles.Admin));
        var claims = context.UserClaims.Where(x => Claims.All.Contains(x.ClaimType) && x.ClaimValue == Claims.Yes);
        var emailPart = text?.Trim() ?? "";

        return await context.Users
            .Where(user => user.Email!.Contains(emailPart))
            .OrderByDescending(user => admins.Any(x => x.UserId == user.Id) || claims.Any(x => x.UserId == user.Id))
            .ThenBy(user => user.Email)
            .ThenBy(user => user.Id)
            .Take(maxResults)
            .Select(user => new UserAccess(
                user.Id,
                user.Email!,
                admins.Any(x => x.UserId == user.Id),
                claims.Where(x => x.UserId == user.Id).Select(x => x.ClaimType!).ToList()))
            .ToListAsync(cancellationToken);
    }
}

/// <param name="Claims">Only those given to the user directly. Administrators have all of them through their role, except "canManageAdmin".</param>
public record UserAccess (Guid Id, string Email, bool IsAdmin, IReadOnlyCollection<string> Claims);
