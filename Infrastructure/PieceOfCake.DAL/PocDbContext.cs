using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.DAL.Configurations;

namespace PieceOfCake.DAL;

/// <remarks>
/// EF Core caches the model, including the <see cref="IResources"/> used to rebuild dish states,
/// so <see cref="IResources"/> must be registered as a singleton.
/// </remarks>
public class PocDbContext(DbContextOptions<PocDbContext> options, IResources resources) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<MeasureUnit> MeasureUnits => Set<MeasureUnit>();
    public DbSet<MealOfTheDayType> MealOfTheDayTypes => Set<MealOfTheDayType>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<Menu> Menus => Set<Menu>();

    protected override void ConfigureConventions (ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Name>()
            .HaveConversion<NameConverter>()
            .HaveMaxLength(NameConverter.MaxLength);
    }

    protected override void OnModelCreating (ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new MeasureUnitConfiguration());
        modelBuilder.ApplyConfiguration(new MealOfTheDayTypeConfiguration());
        modelBuilder.ApplyConfiguration(new DishConfiguration(resources));
        modelBuilder.ApplyConfiguration(new MenuConfiguration());
    }
}
