using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.IngredientFeature.Dtos;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/measure-units")]
public class MeasureUnitsController(IMeasureUnitService service, IResources resources)
    : CrudController<MeasureUnitGetDto, MeasureUnitCreateDto, MeasureUnitUpdateDto>(service, resources)
{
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
