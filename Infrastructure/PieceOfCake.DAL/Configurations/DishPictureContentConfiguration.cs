using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.DAL.Configurations;

internal class DishPictureContentConfiguration : IEntityTypeConfiguration<DishPictureContent>
{
    public void Configure (EntityTypeBuilder<DishPictureContent> builder)
    {
        builder.ToTable("DishPictureContents");
        builder.Property(x => x.Id).ValueGeneratedNever();
    }
}
