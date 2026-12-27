using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Services;

namespace PieceOfCake.WebApi.Controllers;

[ApiController]
[Route("api/meals")]
public class MealsController(IMenuService service) : ControllerBase
{
    /// <summary>
    /// What the signed-in user eats on a date such as 2026-01-31, for each menu they are in.
    /// Menus without a calendar have no meals yet, so they are not in the list.
    /// </summary>
    /// <remarks>
    /// The date is required, because the server doesn't know in which time zone the user is, so what "today" is for them.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyCollection<MenuMealsGetDto>>> GetMine ([BindRequired] DateOnly date, CancellationToken cancellationToken) =>
        Ok(await service.GetMyMealsAsync(date, cancellationToken));
}
