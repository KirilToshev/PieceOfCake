using PieceOfCake.Core.Common.Specifications;

namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// Stores whole aggregates: entities are always returned with their related data.
/// Changes are written by <see cref="IUnitOfWork.SaveAsync"/>.
/// </summary>
public interface IGenericRepository<TEntity> where TEntity : class
{
    Task<IReadOnlyCollection<TEntity>> GetAsync (CancellationToken cancellationToken);

    Task<IReadOnlyCollection<TEntity>> GetAsync (Specification<TEntity> specification, CancellationToken cancellationToken);

    Task<TEntity?> GetByIdAsync (Guid id, CancellationToken cancellationToken);

    Task<TEntity?> FirstOrDefaultAsync (Specification<TEntity> specification, CancellationToken cancellationToken);

    /// <summary>
    /// Checks for a match without loading any entities.
    /// </summary>
    Task<bool> AnyAsync (Specification<TEntity> specification, CancellationToken cancellationToken);

    /// <summary>
    /// Counts the matches without loading any entities.
    /// </summary>
    Task<int> CountAsync (Specification<TEntity> specification, CancellationToken cancellationToken);

    void Insert (TEntity entity);

    void Update (TEntity entity);

    void Delete (TEntity entity);
}
