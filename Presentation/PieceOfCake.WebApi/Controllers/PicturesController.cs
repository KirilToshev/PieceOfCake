using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.WebApi.RateLimiting;

namespace PieceOfCake.WebApi.Controllers;

/// <summary>
/// The pictures of dishes.
/// </summary>
[ApiController]
[Route("api/pictures")]
public class PicturesController(IDishPictureService service) : ControllerBase
{
    /// <summary>
    /// Uploads a picture. Send its id with a dish to put it there, or else it is deleted after a day.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimits.Uploading)]
    // The largest picture, which gets a third larger as text.
    [RequestSizeLimit(3_000_000)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<DishPictureDto>> Upload (DishPictureCreateDto createDto, CancellationToken cancellationToken)
    {
        var result = await service.UploadAsync(createDto, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : Problem(result.Error, statusCode: StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// The picture as JPEG, at most 1600 pixels wide and high.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ActionResult> Get (Guid id, CancellationToken cancellationToken) => Show(id, isSmall: false, cancellationToken);

    /// <summary>
    /// A small version for lists, at most 400 pixels wide and high.
    /// </summary>
    [HttpGet("{id:guid}/small")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ActionResult> GetSmall (Guid id, CancellationToken cancellationToken) => Show(id, isSmall: true, cancellationToken);

    private async Task<ActionResult> Show (Guid id, bool isSmall, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(id, isSmall, cancellationToken);
        if (result.IsFailure)
            return Problem(result.Error, statusCode: StatusCodes.Status404NotFound);

        // A picture never changes, so the browser asks for it once. Only the browser may keep it, because not everyone may see it.
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(result.Value, "image/jpeg");
    }
}
