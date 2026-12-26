namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// Translates between users and their email addresses. Entities only store the id of a user.
/// </summary>
public interface IUserRepository
{
    Task<Guid?> FindIdByEmailAsync (string email, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync (IEnumerable<Guid> userIds, CancellationToken cancellationToken);
}
