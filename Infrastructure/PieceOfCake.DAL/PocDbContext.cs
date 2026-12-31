using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.DAL.Configurations;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL;

/// <remarks>
/// EF Core caches the model, including the <see cref="IResources"/> used to rebuild dish states,
/// so <see cref="IResources"/> must be registered as a singleton.
/// </remarks>
public class PocDbContext(DbContextOptions<PocDbContext> options, IResources resources)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<MeasureUnit> MeasureUnits => Set<MeasureUnit>();
    public DbSet<MealOfTheDayType> MealOfTheDayTypes => Set<MealOfTheDayType>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<DishPicture> DishPictures => Set<DishPicture>();
    public DbSet<Menu> Menus => Set<Menu>();

    /// <summary>
    /// The keys that protect logins. Kept here because the Web API loses its own files whenever it goes to sleep.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions (ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Name>()
            .HaveConversion<NameConverter>()
            .HaveMaxLength(NameConverter.MaxLength);
    }

    protected override void OnModelCreating (ModelBuilder modelBuilder)
    {
        // Adds the tables for users and roles.
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new RoleConfiguration());
        modelBuilder.ApplyConfiguration(new RoleClaimConfiguration());

        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new MeasureUnitConfiguration());
        modelBuilder.ApplyConfiguration(new MealOfTheDayTypeConfiguration());
        modelBuilder.ApplyConfiguration(new DishConfiguration(resources));
        modelBuilder.ApplyConfiguration(new DishPictureConfiguration());
        modelBuilder.ApplyConfiguration(new DishPictureContentConfiguration());
        modelBuilder.ApplyConfiguration(new MenuConfiguration());
    }
}
