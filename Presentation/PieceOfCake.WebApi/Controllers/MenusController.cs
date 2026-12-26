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
    /// Links people who have an account, by their exact email addresses, so they can see the menu.
    /// Each of them gets a free place. Links nobody when one of them has no account or doesn't fit.
    /// </summary>
    [HttpPost("{id:guid}/people/link")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuGetDto>> LinkPeople (Guid id, MenuPeopleDto dto, CancellationToken cancellationToken)
    {
        var result = await service.LinkPeopleAsync(id, dto, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Unlinks people. Everyone can leave a menu with their own address, but only its owner can unlink others.
    /// </summary>
    /// <remarks>
    /// Not a DELETE, because that can't reliably send a list: some clients and proxies drop its body.
    /// </remarks>
    [HttpPost("{id:guid}/people/unlink")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UnlinkPeople (Guid id, MenuPeopleDto dto, CancellationToken cancellationToken)
    {
        var result = await service.UnlinkPeopleAsync(id, dto, cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }
}
