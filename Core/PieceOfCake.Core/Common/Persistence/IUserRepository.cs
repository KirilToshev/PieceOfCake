namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// Translates between users and their email addresses. Entities only store the id of a user.
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// The ids by email address. Addresses without an account are not in the answer.
    /// </summary>
    Task<IReadOnlyDictionary<string, Guid>> FindIdsAsync (IEnumerable<string> emails, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync (IEnumerable<Guid> userIds, CancellationToken cancellationToken);
}
