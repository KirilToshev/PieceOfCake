using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Calendar;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.DAL.Identity;
using System.Text.Json;

namespace PieceOfCake.DAL.Configurations;

internal class MenuConfiguration : IEntityTypeConfiguration<Menu>
{
    public void Configure (EntityTypeBuilder<Menu> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Ignore(x => x.TotalDishesCounter);

        builder.ComplexProperty(x => x.Duration, duration =>
        {
            duration.Property(x => x.StartDate).HasColumnName("StartDate");
            duration.Property(x => x.EndDate).HasColumnName("EndDate");
        });

        // The calendar is only read and written as a whole, so it is one JSON document.
        builder.Property(x => x.Calendar)
            .HasConversion(
                calendar => Serialize(calendar),
                json => Deserialize(json),
                new ValueComparer<IEnumerable<CalendarItem>>(
                    (left, right) => Serialize(left!) == Serialize(right!),
                    calendar => Serialize(calendar).GetHashCode(),
                    calendar => Deserialize(Serialize(calendar))));

        // Menus are private, so they go together with the account of their owner.
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);

        builder.OwnsMany(x => x.People, person =>
        {
            person.ToTable("MenuPerson", table => table.HasCheckConstraint(
                "CK_MenuPerson_UserOrName",
                "([UserId] IS NULL AND [Name] IS NOT NULL) OR ([UserId] IS NOT NULL AND [Name] IS NULL)"));
            person.WithOwner().HasForeignKey("MenuId");
            person.HasKey("MenuId", nameof(MenuPerson.Place));
            person.Property(x => x.Place).ValueGeneratedNever();
            person.HasIndex(nameof(MenuPerson.UserId), "MenuId").IsUnique();

            // Users already cascade to their menus, and SQL Server only allows one such path to a table.
            // So an account can only be deleted after emptying its places in menus of others.
            person.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.OwnsMany(x => x.Invitations, invitation =>
        {
            invitation.ToTable("MenuInvitation");
            invitation.WithOwner().HasForeignKey("MenuId");
            invitation.HasKey("MenuId", nameof(MenuInvitation.Place));
            invitation.Property(x => x.Place).ValueGeneratedNever();
            // SHA-256 as text.
            invitation.Property(x => x.CodeHash).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            invitation.HasIndex(x => x.CodeHash).IsUnique();
        });

        builder.HasMany(x => x.MealOfTheDayTypes)
            .WithMany()
            .UsingEntity(
                "MenuMealOfTheDayType",
                right => right.HasOne(typeof(MealOfTheDayType)).WithMany()
                    .HasForeignKey("MealOfTheDayTypeId").OnDelete(DeleteBehavior.Restrict),
                left => left.HasOne(typeof(Menu)).WithMany()
                    .HasForeignKey("MenuId").OnDelete(DeleteBehavior.Cascade));
        builder.Navigation(x => x.MealOfTheDayTypes).AutoInclude();

        builder.HasMany(x => x.Dishes)
            .WithMany(x => x.Menus)
            .UsingEntity(
                "MenuDish",
                right => right.HasOne(typeof(Dish)).WithMany()
                    .HasForeignKey("DishId").OnDelete(DeleteBehavior.Restrict),
                left => left.HasOne(typeof(Menu)).WithMany()
                    .HasForeignKey("MenuId").OnDelete(DeleteBehavior.Cascade));
        builder.Navigation(x => x.Dishes).AutoInclude();
    }

    private static string Serialize (IEnumerable<CalendarItem> calendar) =>
        JsonSerializer.Serialize(calendar);

    private static IEnumerable<CalendarItem> Deserialize (string json) =>
        JsonSerializer.Deserialize<List<CalendarItem>>(json)!;
}
