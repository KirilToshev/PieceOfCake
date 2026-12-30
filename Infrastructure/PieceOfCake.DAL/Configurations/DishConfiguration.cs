using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.States;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Configurations;

internal class DishConfiguration(IResources resources) : IEntityTypeConfiguration<Dish>
{
    public void Configure (EntityTypeBuilder<Dish> builder)
    {
        // Ids are set by the entities. Without this, EF Core would treat new entities as existing ones.
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Description).HasMaxLength((int)Constants.TEN_THOUSAND);

        builder.Property(x => x.DishState)
            .HasConversion(
                state => state.State,
                value => DishState.Restore(value, resources),
                new ValueComparer<DishState>(
                    (left, right) => left!.State == right!.State,
                    state => state.State.GetHashCode()));

        // Stored as text, so it can be read in the database.
        builder.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(20).IsUnicode(false);

        // Dishes are shared, so they stay when their owner deletes the account.
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(x => x.MealOfTheDayTypes)
            .WithMany()
            .UsingEntity(
                "DishMealOfTheDayType",
                right => right.HasOne(typeof(MealOfTheDayType)).WithMany()
                    .HasForeignKey("MealOfTheDayTypeId").OnDelete(DeleteBehavior.Restrict),
                left => left.HasOne(typeof(Dish)).WithMany()
                    .HasForeignKey("DishId").OnDelete(DeleteBehavior.Cascade));
        builder.Navigation(x => x.MealOfTheDayTypes).AutoInclude();

        builder.OwnsMany(x => x.Ingredients, ingredient =>
        {
            ingredient.ToTable("Ingredients");
            ingredient.WithOwner(x => x.Dish).HasForeignKey("DishId");
            ingredient.Property<int>("Id");
            ingredient.HasKey("Id");

            ingredient.HasOne(x => x.Product).WithMany()
                .HasForeignKey("ProductId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            ingredient.HasOne(x => x.MeasureUnit).WithMany()
                .HasForeignKey("MeasureUnitId").IsRequired().OnDelete(DeleteBehavior.Restrict);

            ingredient.Navigation(x => x.Product).AutoInclude();
            ingredient.Navigation(x => x.MeasureUnit).AutoInclude();
        });
    }
}
