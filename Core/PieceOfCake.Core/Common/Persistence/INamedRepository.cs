using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Paging;

namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// For lists that can get too long to load at once.
/// </summary>
public interface INamedRepository<TEntity> : IGenericRepository<TEntity> where TEntity : class, INamed
{
    /// <summary>
    /// Changes to other items between two pages never make it skip or repeat one. Only an item that gets another name
    /// in the meantime can be missing or come twice, because it moves to another place in the list.
    /// </summary>
    Task<Page<TEntity>> GetPageAsync (PageRequest<TEntity> request, CancellationToken cancellationToken);
}
