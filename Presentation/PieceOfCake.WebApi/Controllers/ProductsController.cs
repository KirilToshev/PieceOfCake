using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/products")]
public class ProductsController(IProductService service, IResources resources)
    : CrudController<ProductGetDto, ProductCreateDto, ProductUpdateDto>(service, resources)
{
    [HttpGet("search")]
    public Task<IReadOnlyCollection<ProductGetDto>> Search (string? text, CancellationToken cancellationToken) =>
        service.SearchAsync(text, cancellationToken);

    [Authorize(Policies.ManageProducts)]
    public override Task<ActionResult<ProductGetDto>> Update (Guid id, ProductUpdateDto updateDto, CancellationToken cancellationToken) =>
        base.Update(id, updateDto, cancellationToken);

    [Authorize(Policies.ManageProducts)]
    public override Task<ActionResult> Delete (Guid id, CancellationToken cancellationToken) =>
        base.Delete(id, cancellationToken);
}
