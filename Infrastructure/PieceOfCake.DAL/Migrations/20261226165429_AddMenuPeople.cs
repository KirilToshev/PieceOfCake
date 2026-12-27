using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261226165429_AddMenuPeople : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MenuPerson",
            columns: table => new
            {
                Place = table.Column<int>(type: "int", nullable: false),
                MenuId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuPerson", x => new { x.MenuId, x.Place });
                table.ForeignKey(
                    name: "FK_MenuPerson_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MenuPerson_Menus_MenuId",
                    column: x => x.MenuId,
                    principalTable: "Menus",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MenuPerson_UserId_MenuId",
            table: "MenuPerson",
            columns: new[] { "UserId", "MenuId" },
            unique: true);

        // Owners get place 1 when they create a menu, so give it to the owners of the existing menus too.
        migrationBuilder.Sql(
            "INSERT INTO MenuPerson (MenuId, Place, UserId) SELECT Id, 1, OwnerId FROM Menus WHERE OwnerId IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MenuPerson");
    }
}
