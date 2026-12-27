namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// Translates between users and their email addresses. Entities only store the id of a user.
/// </summary>
public interface IUserRepository
{
    Task<Guid?> FindIdByEmailAsync (string email, CancellationToken cancellationToken);

    /// <summary>
    /// The email addresses by user id. Ids without an account are not in the answer.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync (IEnumerable<Guid> userIds, CancellationToken cancellationToken);
}
