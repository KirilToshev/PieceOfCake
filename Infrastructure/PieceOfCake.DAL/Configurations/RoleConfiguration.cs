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
    public void Configure (EntityTypeBuilder<IdentityRole<Guid>> builder) =>
        builder.HasData(
            NewRole("0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01", Roles.Admin),
            NewRole("5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02", Roles.Reviewer));

    // The stamp is random by default. Then EF Core would see a change every time.
    private static IdentityRole<Guid> NewRole (string id, string name) =>
        new() { Id = Guid.Parse(id), Name = name, NormalizedName = name.ToUpperInvariant(), ConcurrencyStamp = id };
}
