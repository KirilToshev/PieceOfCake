using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261229214202_AddDishVisibility : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Visibility",
            table: "Dishes",
            type: "varchar(20)",
            unicode: false,
            maxLength: 20,
            nullable: false,
            defaultValue: "Private");

        // Nobody has reviewed the dishes that users added, so those stay private.
        // The others have no owner, so only administrators would see them.
        migrationBuilder.Sql("UPDATE Dishes SET Visibility = 'Public' WHERE OwnerId IS NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Visibility",
            table: "Dishes");
    }
}
