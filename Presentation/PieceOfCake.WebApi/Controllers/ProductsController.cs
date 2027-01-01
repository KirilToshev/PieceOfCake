using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/products")]
public class ProductsController(IProductService service, IResources resources)
    : CrudController<ProductGetDto, ProductCreateDto, ProductUpdateDto>(service, resources)
{
    /// <summary>
    /// The public products page by page, or the private ones that you can see, your own first.
    /// </summary>
    [HttpGet("page")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageDto<ProductGetDto>>> GetPage (
        [FromQuery] PageQueryDto query, CancellationToken cancellationToken, bool isPrivate = false)
    {
        var result = await service.GetPageAsync(query, isPrivate, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : Problem(result.Error, statusCode: StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// For the form of a dish: finds the public products, and the private ones of the dish's owner.
    /// </summary>
    /// <param name="dishId">The dish that you change. Leave it out for a new one.</param>
    [HttpGet("search")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<IdNameDto<Guid>>>> Search (string? text, Guid? dishId, CancellationToken cancellationToken)
    {
        var result = await service.SearchAsync(text, dishId, cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(result.Error, statusCode: StatusCodes.Status404NotFound);
    }
}
