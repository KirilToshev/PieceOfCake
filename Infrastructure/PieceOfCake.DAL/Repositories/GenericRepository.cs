using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;

namespace PieceOfCake.DAL.Repositories;

internal abstract class GenericRepository<TEntity>(PocDbContext context) : IGenericRepository<TEntity>
    where TEntity : GuidEntity
{
    private readonly DbSet<TEntity> _entities = context.Set<TEntity>();

    public async Task<IReadOnlyCollection<TEntity>> GetAsync (CancellationToken cancellationToken) =>
        await _entities.ToListAsync(cancellationToken);

    public async Task<IReadOnlyCollection<TEntity>> GetAsync (Specification<TEntity> specification, CancellationToken cancellationToken) =>
        await _entities.Where(specification.ToExpression()).ToListAsync(cancellationToken);

    // FindAsync could return a tracked entity without its related data.
    public Task<TEntity?> GetByIdAsync (Guid id, CancellationToken cancellationToken) =>
        _entities.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public Task<TEntity?> FirstOrDefaultAsync (Specification<TEntity> specification, CancellationToken cancellationToken) =>
        _entities.FirstOrDefaultAsync(specification.ToExpression(), cancellationToken);

    public Task<bool> AnyAsync (Specification<TEntity> specification, CancellationToken cancellationToken) =>
        _entities.AnyAsync(specification.ToExpression(), cancellationToken);

    public Task<int> CountAsync (Specification<TEntity> specification, CancellationToken cancellationToken) =>
        _entities.CountAsync(specification.ToExpression(), cancellationToken);

    public void Insert (TEntity entity) => _entities.Add(entity);

    public void Update (TEntity entity)
    {
        // Changes to tracked entities are found on save. DbSet.Update would also rewrite every related entity.
        if (context.Entry(entity).State == EntityState.Detached)
            _entities.Update(entity);
    }

    public void Delete (TEntity entity) => _entities.Remove(entity);
}
