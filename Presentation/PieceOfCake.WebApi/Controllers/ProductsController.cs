using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.IngredientFeature.Dtos;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/products")]
public class ProductsController(IProductService service, IResources resources)
    : CrudController<ProductGetDto, ProductCreateDto, ProductUpdateDto>(service, resources);
