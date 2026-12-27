using CSharpFunctionalExtensions;
using System.Linq.Expressions;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.Application.Common.Services;

public abstract class BaseService<IRepository, TEntity> : IDisposable
    where IRepository : IGenericRepository<TEntity>
    where TEntity : class
{
    public BaseService (IResources i18n, IUnitOfWork unitOfWork)
    {
        I18N = i18n ?? throw new ArgumentNullException(nameof(i18n));
        UnitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    protected IResources I18N { get; }

    protected IUnitOfWork UnitOfWork { get; }

    protected abstract IRepository Repository { get; }

    protected virtual async Task<Result<TEntity>> GetEntityAsync (Guid id, CancellationToken cancellationToken)
    {
        var entity = await Repository.GetByIdAsync(id, cancellationToken);

        return entity == null ? NotFound(id) : Result.Success(entity);
    }

    protected Result<TEntity> NotFound (Guid id) =>
        Result.Failure<TEntity>(I18N.GenereteSentence(x => x.UserErrors.IdNotFound, x => id.ToString()));

    /// <summary>
    /// Something can't be deleted while dishes or menus use it. The message says how many do.
    /// </summary>
    protected Result CheckNotInUse (Expression<Func<IResources, string>> itemName, int dishes = 0, int menus = 0)
    {
        if (dishes == 0 && menus == 0)
            return Result.Success();

        var users = new List<string>();
        if (dishes > 0)
            users.Add(I18N.CommonTerms.Dishes(dishes));
        if (menus > 0)
            users.Add(I18N.CommonTerms.Menus(menus));

        return Result.Failure(I18N.GenereteSentence(
            x => x.UserErrors.ItemIsInUse, itemName, x => string.Join($" {x.CommonTerms.And} ", users)));
    }

    public Task<int> SaveAsync(CancellationToken cancellationToken)
    {
        return UnitOfWork.SaveAsync(cancellationToken);
    }

    public void Dispose ()
    {
        UnitOfWork.Dispose();
    }
}
