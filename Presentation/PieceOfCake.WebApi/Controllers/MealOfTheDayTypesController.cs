using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.DishFeature.Dtos;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/meal-of-the-day-types")]
public class MealOfTheDayTypesController(IMealOfTheDayTypeService service, IResources resources)
    : CrudController<MealOfTheDayTypeDto, MealOfTheDayTypeCreateDto, MealOfTheDayTypeUpdateDto>(service, resources);
