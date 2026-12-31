using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Configurations;

internal class DishPictureConfiguration : IEntityTypeConfiguration<DishPicture>
{
    public void Configure (EntityTypeBuilder<DishPicture> builder)
    {
        builder.ToTable("DishPictures");
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Deletes a picture together with its dish.
        builder.HasOne<Dish>().WithMany(x => x.Pictures).HasForeignKey(x => x.DishId).OnDelete(DeleteBehavior.Cascade);
        // Pictures stay with the dishes that stay when someone deletes their account.
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UploaderId).OnDelete(DeleteBehavior.SetNull);

        // In its own table, so reading a list of dishes doesn't touch the pictures themselves.
        builder.HasOne(x => x.Content).WithOne().HasForeignKey<DishPictureContent>(x => x.Id).OnDelete(DeleteBehavior.Cascade);
    }
}
