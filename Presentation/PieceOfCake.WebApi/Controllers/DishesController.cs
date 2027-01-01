using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/dishes")]
public class DishesController(IDishService service, IResources resources)
    : CrudController<DishDto, DishCreateDto, DishUpdateDto>(service, resources)
{
    /// <summary>
    /// The public dishes page by page, or your own private ones. Administrators can also search the private dishes of others.
    /// </summary>
    [HttpGet("page")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageDto<DishDto>>> GetPage (
        [FromQuery] PageQueryDto query, CancellationToken cancellationToken, bool isPrivate = false, bool includePrivate = false)
    {
        var result = await service.GetPageAsync(query, isPrivate, includePrivate, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : Problem(result.Error, statusCode: result.Error == resources.UserErrors.OnlyAdminCanSearchPrivateDishes
                ? StatusCodes.Status403Forbidden
                : StatusCodes.Status400BadRequest);
    }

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

    /// <summary>
    /// The dishes that wait for approval, the one that waits longest first.
    /// </summary>
    [HttpGet("awaiting-approval")]
    [Authorize(Policy = Policies.ReviewDishes)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public Task<IReadOnlyCollection<DishDto>> GetAwaitingApproval (CancellationToken cancellationToken) =>
        service.GetAwaitingApprovalAsync(cancellationToken);

    /// <summary>
    /// Asks the reviewers to make your dish public. Administrators can also ask it for the dishes of others.
    /// </summary>
    [HttpPost("{id:guid}/approval-request")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DishDto>> AskForApproval (Guid id, CancellationToken cancellationToken)
    {
        var result = await service.AskForApprovalAsync(id, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Takes back the request. The dish stays private.
    /// </summary>
    [HttpDelete("{id:guid}/approval-request")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DishDto>> WithdrawFromApproval (Guid id, CancellationToken cancellationToken)
    {
        var result = await service.WithdrawFromApprovalAsync(id, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    /// <summary>
    /// Makes a dish that waits for approval public, together with its products.
    /// </summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Policies.ReviewDishes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Approve (Guid id, DishApproveDto approveDto, CancellationToken cancellationToken)
    {
        var result = await service.ApproveAsync(id, approveDto, cancellationToken);
        return result.IsSuccess ? NoContent() : await ReviewFailureAsync(id, result.Error, cancellationToken);
    }

    /// <summary>
    /// Refuses a dish that waits for approval, or makes a public one private again. The owner can read the reason.
    /// </summary>
    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.ReviewDishes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Reject (Guid id, DishRejectDto rejectDto, CancellationToken cancellationToken)
    {
        var result = await service.RejectAsync(id, rejectDto, cancellationToken);
        return result.IsSuccess ? NoContent() : await ReviewFailureAsync(id, result.Error, cancellationToken);
    }

    /// <summary>
    /// Reviewers can't change most dishes, so here that isn't the reason for a refusal.
    /// </summary>
    private async Task<ActionResult> ReviewFailureAsync (Guid id, string error, CancellationToken cancellationToken)
    {
        var dish = await service.GetByIdAsync(id, cancellationToken);
        return Problem(error, statusCode: dish.IsFailure ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest);
    }
}
