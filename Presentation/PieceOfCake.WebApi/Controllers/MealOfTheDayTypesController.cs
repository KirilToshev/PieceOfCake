using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.DishFeature;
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

    /// <summary>
    /// Moves a meal type to another place in the day. 1 is the first, and a number that is too high means the last.
    /// The answer is the whole list in its new order.
    /// </summary>
    [HttpPut("{id:guid}/position")]
    [Authorize(Policies.ManageMealTypes)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<MealOfTheDayTypeDto>>> Move (
        Guid id, MealOfTheDayTypeMoveDto moveDto, CancellationToken cancellationToken)
    {
        var result = await service.MoveAsync(id, moveDto.Position, cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(result.Error, statusCode: StatusCodes.Status404NotFound);
    }

    [Authorize(Policies.ManageMealTypes)]
    public override Task<ActionResult> Delete (Guid id, CancellationToken cancellationToken) =>
        base.Delete(id, cancellationToken);
}
