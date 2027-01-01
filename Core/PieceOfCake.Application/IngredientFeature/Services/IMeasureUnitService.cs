using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Application.IngredientFeature.Services;

public interface IMeasureUnitService : 
    ICreateAndUpdateService<MeasureUnitGetDto, MeasureUnitCreateDto, MeasureUnitUpdateDto>
{
    Task<Result<PageDto<MeasureUnitGetDto>>> GetPageAsync (PageQueryDto query, CancellationToken cancellationToken);
}
