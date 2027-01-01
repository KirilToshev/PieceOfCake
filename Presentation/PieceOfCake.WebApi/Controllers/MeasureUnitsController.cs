using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/measure-units")]
public class MeasureUnitsController(IMeasureUnitService service, IResources resources)
    : CrudController<MeasureUnitGetDto, MeasureUnitCreateDto, MeasureUnitUpdateDto>(service, resources)
{
    /// <summary>
    /// The list page by page, sorted by name.
    /// </summary>
    [HttpGet("page")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageDto<MeasureUnitGetDto>>> GetPage (
        [FromQuery] PageQueryDto query, CancellationToken cancellationToken)
    {
        var result = await service.GetPageAsync(query, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : Problem(result.Error, statusCode: StatusCodes.Status400BadRequest);
    }

    [Authorize(Policies.ManageMeasureUnits)]
    public override Task<ActionResult<MeasureUnitGetDto>> Create (MeasureUnitCreateDto createDto, CancellationToken cancellationToken) =>
        base.Create(createDto, cancellationToken);

    [Authorize(Policies.ManageMeasureUnits)]
    public override Task<ActionResult<MeasureUnitGetDto>> Update (Guid id, MeasureUnitUpdateDto updateDto, CancellationToken cancellationToken) =>
        base.Update(id, updateDto, cancellationToken);

    [Authorize(Policies.ManageMeasureUnits)]
    public override Task<ActionResult> Delete (Guid id, CancellationToken cancellationToken) =>
        base.Delete(id, cancellationToken);
}
