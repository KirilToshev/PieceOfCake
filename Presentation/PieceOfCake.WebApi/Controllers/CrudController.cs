using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.Common.Dtos;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

/// <summary>
/// The endpoints that all features share, and the translation of a <see cref="Result"/> into an HTTP response.
/// Override one to say who may use it.
/// </summary>
[ApiController]
public abstract class CrudController<TGetDto, TCreateDto, TUpdateDto>(
    ICreateAndUpdateService<TGetDto, TCreateDto, TUpdateDto> service,
    IResources resources) : ControllerBase
    where TGetDto : IdDto<Guid>
    where TUpdateDto : IUpdateDto
{
    [HttpGet]
    public async Task<IReadOnlyCollection<TGetDto>> GetAll (CancellationToken cancellationToken) =>
        await service.GetAllAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TGetDto>> GetById (Guid id, CancellationToken cancellationToken)
    {
        var result = await service.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : Problem(result.Error, statusCode: StatusCodes.Status404NotFound);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public virtual async Task<ActionResult<TGetDto>> Create (TCreateDto createDto, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(createDto, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : Problem(result.Error, statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public virtual async Task<ActionResult<TGetDto>> Update (Guid id, TUpdateDto updateDto, CancellationToken cancellationToken)
    {
        if (id != updateDto.Id)
            return Problem(resources.UserErrors.IdMismatch, statusCode: StatusCodes.Status400BadRequest);

        var result = await service.UpdateAsync(updateDto, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : await FailureAsync(id, result.Error, StatusCodes.Status400BadRequest, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public virtual async Task<ActionResult> Delete (Guid id, CancellationToken cancellationToken)
    {
        // An existing item can only be refused because it is still in use.
        var result = await service.DeleteAsync(id, cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : await FailureAsync(id, result.Error, StatusCodes.Status409Conflict, cancellationToken);
    }

    /// <summary>
    /// Results only carry a message, so this checks whether the item is missing, belongs to someone else,
    /// or a business rule failed.
    /// </summary>
    protected async Task<ActionResult> FailureAsync (Guid id, string error, int ruleStatusCode, CancellationToken cancellationToken)
    {
        var item = await service.GetByIdAsync(id, cancellationToken);
        var statusCode = item.IsFailure ? StatusCodes.Status404NotFound
            : item.Value is IOwnedDto { CanChange: false } ? StatusCodes.Status403Forbidden
            : ruleStatusCode;
        return Problem(error, statusCode: statusCode);
    }
}
