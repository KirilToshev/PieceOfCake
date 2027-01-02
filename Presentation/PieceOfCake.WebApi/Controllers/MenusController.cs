using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.RateLimiting;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/menus")]
public class MenusController(IMenuService service, IResources resources)
    : CrudController<MenuGetDto, MenuCreateDto, MenuUpdateDto>(service, resources)
{
    /// <summary>
    /// Fills the whole calendar of the menu with random dishes and saves it, replacing the current one.
    /// To choose the dishes first, shuffle it instead.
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
    /// Proposes a calendar with other dishes, in place of the ones that weren't selected, or of only one dish. This saves nothing.
    /// Send the answer back to shuffle it again, or to save it.
    /// </summary>
    [HttpPost("{id:guid}/calendar/shuffle")]
    [ProducesResponseType<CalendarItemDto[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CalendarItemDto[]>> ShuffleCalendar (Guid id, CalendarShuffleDto dto, CancellationToken cancellationToken)
    {
        var result = await service.ShuffleCalendarAsync(id, dto, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Saves a calendar, for example the last proposal. Everyone in the menu sees it then.
    /// </summary>
    [HttpPut("{id:guid}/calendar")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuGetDto>> UpdateCalendar (Guid id, CalendarUpdateDto dto, CancellationToken cancellationToken)
    {
        var result = await service.UpdateCalendarAsync(id, dto, cancellationToken);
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

    /// <summary>
    /// Makes a link with which someone can take a free place, or the place of someone without an account.
    /// It works once, for 7 days, and replaces the previous link for that place.
    /// The owner sends it to that person themselves.
    /// </summary>
    [HttpPost("{id:guid}/invitations/{place:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuInvitationCreatedDto>> Invite (Guid id, ushort place, CancellationToken cancellationToken)
    {
        var result = await service.InviteAsync(id, place, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// The link for this place stops working.
    /// </summary>
    [HttpDelete("{id:guid}/invitations/{place:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CancelInvitation (Guid id, ushort place, CancellationToken cancellationToken)
    {
        var result = await service.CancelInvitationAsync(id, place, cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }
}
