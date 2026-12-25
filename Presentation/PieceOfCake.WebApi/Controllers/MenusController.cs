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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuGetDto>> GenerateCalendar (Guid id, CancellationToken cancellationToken)
    {
        var result = await service.GenerateDishesListAsync(id, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }
}
