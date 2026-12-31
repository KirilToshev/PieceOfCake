using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Configurations;

internal class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure (EntityTypeBuilder<Product> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();
        // Stored as text, so it can be read in the database.
        builder.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(20).IsUnicode(false);

        // Public products stay when their owner deletes the account, and so do the private ones in dishes that stay.
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.SetNull);

        // Private products of different people can have the same name, also after they deleted their accounts.
        builder.HasIndex(x => x.Name).IsUnique().HasFilter("[Visibility] = 'Public'");
        builder.HasIndex(x => new { x.OwnerId, x.Name }).IsUnique().HasFilter("[Visibility] = 'Private' AND [OwnerId] IS NOT NULL");
    }
}
