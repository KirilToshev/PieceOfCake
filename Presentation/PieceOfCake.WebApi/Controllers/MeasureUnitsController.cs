using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Application.IngredientFeature.Dtos;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.Controllers;

[Route("api/measure-units")]
public class MeasureUnitsController(IMeasureUnitService service, IResources resources)
    : CrudController<MeasureUnitGetDto, MeasureUnitCreateDto, MeasureUnitUpdateDto>(service, resources);
