using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/dishes")]
public class DishesController(IDishService service, IResources resources)
    : CrudController<DishDto, DishCreateDto, DishUpdateDto>(service, resources)
{
    /// <summary>
    /// Finds your own and all public dishes. Administrators can also ask for the private dishes of others.
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyCollection<DishDto>>> Search (
        string? text, CancellationToken cancellationToken, bool includePrivate = false)
    {
        var result = await service.SearchAsync(text, includePrivate, cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(result.Error, statusCode: StatusCodes.Status403Forbidden);
    }
}
