using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.RateLimiting;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/menus")]
public class MenusController(IMenuService service, IResources resources)
    : CrudController<MenuGetDto, MenuCreateDto, MenuUpdateDto>(service, resources)
{
    /// <summary>
    /// Fills the calendar of the menu with dishes, replacing the current one.
    /// </summary>
    [HttpPost("{id:guid}/calendar")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuGetDto>> GenerateCalendar (Guid id, CancellationToken cancellationToken)
    {
        var result = await service.GenerateDishesListAsync(id, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Adds a registered user by their exact email address, so they can see the menu, or someone without an account by name.
    /// They get the first free place. To make room, raise the number of people of the menu.
    /// </summary>
    [HttpPost("{id:guid}/people")]
    [EnableRateLimiting(RateLimits.FindingPeople)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MenuGetDto>> AddPerson (Guid id, MenuPersonAddDto dto, CancellationToken cancellationToken)
    {
        var result = await service.AddPersonAsync(id, dto, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Empties a place. Users can leave a menu this way, but only its owner can remove others.
    /// </summary>
    [HttpDelete("{id:guid}/people/{place:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemovePerson (Guid id, ushort place, CancellationToken cancellationToken)
    {
        var result = await service.RemovePersonAsync(id, place, cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }
}
