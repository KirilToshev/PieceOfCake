using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.MenuFeature.Dtos;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Resources;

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
    /// Links someone who has an account to a free place, so they can see the menu. Someone who already has a place moves.
    /// </summary>
    [HttpPut("{id:guid}/people/{place:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuGetDto>> LinkPerson (Guid id, ushort place, MenuPersonUpdateDto dto, CancellationToken cancellationToken)
    {
        var result = await service.LinkPersonAsync(id, place, dto, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Empties a place. Everyone can leave a menu this way, but only its owner can remove others.
    /// </summary>
    [HttpDelete("{id:guid}/people/{place:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UnlinkPerson (Guid id, ushort place, CancellationToken cancellationToken)
    {
        var result = await service.UnlinkPersonAsync(id, place, cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }
}
