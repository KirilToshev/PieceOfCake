namespace PieceOfCake.Core.Common.Persistence;

public interface IUnitOfWork : IDisposable
{
    IMeasureUnitRepository MeasureUnitRepository { get; }
    IProductRepository ProductRepository { get; }
    IDishRepository DishRepository { get; }
    IDishPictureRepository DishPictureRepository { get; }
    IMenuRepository MenuRepository { get; }
    IMealOfTheDayTypeRepository MealOfTheDayTypeRepository { get; }
    IUserRepository UserRepository { get; }

    Task<int> SaveAsync (CancellationToken cancellationToken);

    //IGenericRepository<TEntity> GetRepositoryByType<TEntity>() where TEntity : Entity;
}
