using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.DAL.Repositories;

internal class ProductRepository(PocDbContext context) : NamedRepository<Product>(context), IProductRepository;
