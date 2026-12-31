using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.DAL.Repositories;

namespace PieceOfCake.DAL;

public sealed class UnitOfWork(PocDbContext context) : IUnitOfWork
{
    public IMeasureUnitRepository MeasureUnitRepository { get; } = new MeasureUnitRepository(context);
    public IProductRepository ProductRepository { get; } = new ProductRepository(context);
    public IDishRepository DishRepository { get; } = new DishRepository(context);
    public IDishPictureRepository DishPictureRepository { get; } = new DishPictureRepository(context);
    public IMenuRepository MenuRepository { get; } = new MenuRepository(context);
    public IMealOfTheDayTypeRepository MealOfTheDayTypeRepository { get; } = new MealOfTheDayTypeRepository(context);
    public IUserRepository UserRepository { get; } = new UserRepository(context);

    public Task<int> SaveAsync (CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public void Dispose () => context.Dispose();
}
