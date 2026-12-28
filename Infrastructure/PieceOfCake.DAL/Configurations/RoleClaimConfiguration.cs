using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Configurations;

/// <summary>
/// Administrators have every claim through their role. So the rest of the code only has to look at the claims.
/// </summary>
internal class RoleClaimConfiguration : IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure (EntityTypeBuilder<IdentityRoleClaim<Guid>> builder) =>
        builder.HasData(
            NewClaim(1, Claims.CanEdit),
            NewClaim(2, Claims.CanReview));

    private static IdentityRoleClaim<Guid> NewClaim (int id, string name) =>
        new() { Id = id, RoleId = RoleConfiguration.AdminId, ClaimType = name, ClaimValue = Claims.Yes };
}
