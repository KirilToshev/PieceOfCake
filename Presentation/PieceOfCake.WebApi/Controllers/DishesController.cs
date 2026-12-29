using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/dishes")]
public class DishesController(IDishService service, IResources resources)
    : CrudController<DishDto, DishCreateDto, DishUpdateDto>(service, resources)
{
    [HttpGet("search")]
    public Task<IReadOnlyCollection<DishDto>> Search (string? text, CancellationToken cancellationToken) =>
        service.SearchAsync(text, cancellationToken);
}
