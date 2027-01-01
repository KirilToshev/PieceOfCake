using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.DAL.Repositories;

internal class MeasureUnitRepository(PocDbContext context) : NamedRepository<MeasureUnit>(context), IMeasureUnitRepository;
