using PieceOfCake.Application.DishFeature.Dtos.Mapping;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;

namespace PieceOfCake.Application.MenuFeature.Dtos.Mapping;

public static class MenuMapping
{
    public static MenuGetDto MapToGetDto(this Menu menu,
        IEnumerable<MealOfTheDayType> mealOfTheDayTypesList,
        IEnumerable<Dish> dishesList,
        IEnumerable<MenuPersonGetDto> people,
        string? ownerEmail,
        bool canChange)
    {
        return new MenuGetDto
        {
            Id = menu.Id,
            Name = menu.Name?.Value,
            OwnerEmail = ownerEmail,
            StartDate = menu.Duration.StartDate,
            EndDate = menu.Duration.EndDate,
            DaysDifference = menu.Duration.DaysDifference,
            NumberOfPeople = menu.NumberOfPeople,
            People = people,
            CanChange = canChange,
            MealOfTheDayTypes = menu.MealOfTheDayTypes.InOrder().Select(mt => mt.MapToGetDto()),
            CalendarItems = menu.Calendar.Select(c => c.MapToDto(mealOfTheDayTypesList, dishesList))
        };
    }

    public static MenuTitleDto MapToTitleDto (this Menu menu, string? ownerEmail) => new()
    {
        Id = menu.Id,
        OwnerEmail = ownerEmail,
        StartDate = menu.Duration.StartDate,
        EndDate = menu.Duration.EndDate,
        Name = menu.Name?.Value
    };
}
