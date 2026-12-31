using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.WebApi.Controllers;

/// <summary>
/// For whoever got a link to a menu. They need an account, because the place in the menu becomes theirs.
/// </summary>
[ApiController]
[Route("api/invitations")]
public class InvitationsController(IInvitationService service) : ControllerBase
{
    /// <summary>
    /// Which menu the invitation is for. Looking doesn't use it up.
    /// </summary>
    [HttpGet("{code}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvitationGetDto>> Get (string code, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(code, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : Problem(result.Error, statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Takes the place in the menu. After that, the invitation doesn't work anymore.
    /// </summary>
    [HttpPost("{code}/accept")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Accept (string code, CancellationToken cancellationToken)
    {
        var result = await service.AcceptAsync(code, cancellationToken);
        if (result.IsSuccess)
            return NoContent();

        // An invitation that works can only be refused because the user is in the menu already.
        var invitation = await service.GetAsync(code, cancellationToken);
        return Problem(result.Error, statusCode: invitation.IsSuccess ? StatusCodes.Status400BadRequest : StatusCodes.Status404NotFound);
    }
}
