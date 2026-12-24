using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.DishFeature.Dtos;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/dishes")]
public class DishesController(IDishService service, IResources resources)
    : CrudController<DishDto, DishCreateDto, DishUpdateDto>(service, resources);
