using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.DishFeature.Dtos;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/meal-of-the-day-types")]
public class MealOfTheDayTypesController(IMealOfTheDayTypeService service, IResources resources)
    : CrudController<MealOfTheDayTypeDto, MealOfTheDayTypeCreateDto, MealOfTheDayTypeUpdateDto>(service, resources)
{
    [Authorize(Policies.ManageMealTypes)]
    public override Task<ActionResult<MealOfTheDayTypeDto>> Create (MealOfTheDayTypeCreateDto createDto, CancellationToken cancellationToken) =>
        base.Create(createDto, cancellationToken);

    [Authorize(Policies.ManageMealTypes)]
    public override Task<ActionResult<MealOfTheDayTypeDto>> Update (Guid id, MealOfTheDayTypeUpdateDto updateDto, CancellationToken cancellationToken) =>
        base.Update(id, updateDto, cancellationToken);

    [Authorize(Policies.ManageMealTypes)]
    public override Task<ActionResult> Delete (Guid id, CancellationToken cancellationToken) =>
        base.Delete(id, cancellationToken);
}
