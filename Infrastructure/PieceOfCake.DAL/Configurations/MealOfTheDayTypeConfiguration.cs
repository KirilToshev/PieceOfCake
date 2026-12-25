using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.DAL.Configurations;

internal class MealOfTheDayTypeConfiguration : IEntityTypeConfiguration<MealOfTheDayType>
{
    public void Configure (EntityTypeBuilder<MealOfTheDayType> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
