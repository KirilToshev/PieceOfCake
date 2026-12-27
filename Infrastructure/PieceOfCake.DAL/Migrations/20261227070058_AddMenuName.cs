using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261227070058_AddMenuName : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "Menus",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Name",
            table: "Menus");
    }
}
