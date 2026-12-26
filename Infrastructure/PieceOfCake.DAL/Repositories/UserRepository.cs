using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Persistence;

namespace PieceOfCake.DAL.Repositories;

internal class UserRepository(PocDbContext context) : IUserRepository
{
    public async Task<IReadOnlyDictionary<string, Guid>> FindIdsAsync (IEnumerable<string> emails, CancellationToken cancellationToken)
    {
        // ASP.NET Core Identity stores the addresses in this form too, to ignore capitals and to find them fast.
        var normalizer = new UpperInvariantLookupNormalizer();
        var emailPairs = emails.Distinct().Select(email => (Email: email, Normalized: normalizer.NormalizeEmail(email))).ToList();
        var normalizedEmails = emailPairs.Select(x => x.Normalized).ToList();

        var users = await context.Users.Where(user => normalizedEmails.Contains(user.NormalizedEmail))
            .Select(user => new { user.Id, user.NormalizedEmail })
            .ToListAsync(cancellationToken);

        return emailPairs
            .Join(users, pair => pair.Normalized, user => user.NormalizedEmail, (pair, user) => (pair.Email, user.Id))
            .ToDictionary(x => x.Email, x => x.Id);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync (IEnumerable<Guid> userIds, CancellationToken cancellationToken) =>
        await context.Users.Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Email })
            .ToDictionaryAsync(user => user.Id, user => user.Email!, cancellationToken);
}
