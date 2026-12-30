using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Persistence;

namespace PieceOfCake.DAL.Repositories;

internal class UserRepository(PocDbContext context) : IUserRepository
{
    public Task<Guid?> FindIdByEmailAsync (string email, CancellationToken cancellationToken)
    {
        // ASP.NET Core Identity stores the address in this form too, to ignore capitals and to find it fast.
        var normalizedEmail = new UpperInvariantLookupNormalizer().NormalizeEmail(email);

        return context.Users.Where(user => user.NormalizedEmail == normalizedEmail)
            .Select(user => (Guid?)user.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync (IEnumerable<Guid> userIds, CancellationToken cancellationToken) =>
        await context.Users.Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.DisplayName, user.Email })
            .ToDictionaryAsync(user => user.Id, user => user.DisplayName?.Value ?? user.Email!, cancellationToken);

    public async Task DeleteAsync (Guid userId, CancellationToken cancellationToken)
    {
        if (await context.Users.FindAsync([userId], cancellationToken) is { } user)
            context.Users.Remove(user);
    }
}
