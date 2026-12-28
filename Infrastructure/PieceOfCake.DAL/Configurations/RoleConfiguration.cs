using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Configurations;

/// <summary>
/// Adds the roles with a migration, because the code needs them in every database.
/// </summary>
internal class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public static readonly Guid AdminId = Guid.Parse("0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01");

    public void Configure (EntityTypeBuilder<IdentityRole<Guid>> builder) =>
        builder.HasData(new IdentityRole<Guid>
        {
            Id = AdminId,
            Name = Roles.Admin,
            NormalizedName = Roles.Admin.ToUpperInvariant(),
            // Random by default. Then EF Core would see a change every time.
            ConcurrencyStamp = AdminId.ToString()
        });
}
