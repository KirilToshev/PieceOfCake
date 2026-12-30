namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// The little that the business rules need to know about accounts. Entities only store the id of a user.
/// </summary>
public interface IUserRepository
{
    Task<Guid?> FindIdByEmailAsync (string email, CancellationToken cancellationToken);

    /// <summary>
    /// What others see of these users, by their id: the display name, or the email address of someone without one.
    /// Ids without an account are not in the answer.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync (IEnumerable<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the account. Their dishes stay, without an owner. The database refuses it while they have a place in a menu.
    /// </summary>
    Task DeleteAsync (Guid userId, CancellationToken cancellationToken);
}
