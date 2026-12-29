using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Calendar;

namespace PieceOfCake.Application.MenuFeature.Dtos.Mapping;

public static class CalendarMapping
{
    public static CalendarItemDto MapToDto(this CalendarItem calendar, 
        IEnumerable<MealOfTheDayType> mealOfTheDayTypesList,
        IEnumerable<Dish> dishesList)
    {
        var dishes = dishesList.ToDictionary(x => x.Id);
        return new CalendarItemDto
        {
            Date = calendar.Date,
            // The order can have changed since the calendar was made.
            MealOfTheDayTypeDtos = mealOfTheDayTypesList.InOrder().Join(calendar.MealOfTheDayTypes, type => type.Id, mt => mt.Id, (type, mt) =>
            {
                return new MealOfTheDayTypeCalendarDto
                {
                    Id = mt.Id,
                    Name = type.Name,
                    Dishes = mt.Dishes.Select(d =>
                    {
                        return new DishInCalenderDto
                        {
                            Id = d.Id,
                            Name = dishes[d.Id].Name
                        };
                    })
                };
            })
        };
    }
}
