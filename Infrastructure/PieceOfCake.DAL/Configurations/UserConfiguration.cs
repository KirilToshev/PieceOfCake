using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Configurations;

internal class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure (EntityTypeBuilder<User> builder) =>
        // Columns in the table of the users, because everyone has settings.
        builder.ComplexProperty(x => x.Settings, settings =>
            settings.Property(x => x.Language).HasMaxLength(10).IsUnicode(false));
}
