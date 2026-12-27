using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261227162148_ConfirmExistingEmails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // From now on, an account needs a confirmed address to sign in. Until now only we could register,
        // because the API is closed to other IP addresses. So the existing accounts don't need a code.
        migrationBuilder.Sql("UPDATE AspNetUsers SET EmailConfirmed = 1;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Nothing to undo: the earlier version doesn't look at this.
    }
}
