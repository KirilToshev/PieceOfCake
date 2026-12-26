using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.IngredientFeature.Dtos;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/products")]
public class ProductsController(IProductService service, IResources resources)
    : CrudController<ProductGetDto, ProductCreateDto, ProductUpdateDto>(service, resources)
{
    [Authorize(Policies.ManageProducts)]
    public override Task<ActionResult<ProductGetDto>> Update (Guid id, ProductUpdateDto updateDto, CancellationToken cancellationToken) =>
        base.Update(id, updateDto, cancellationToken);

    [Authorize(Policies.ManageProducts)]
    public override Task<ActionResult> Delete (Guid id, CancellationToken cancellationToken) =>
        base.Delete(id, cancellationToken);
}
