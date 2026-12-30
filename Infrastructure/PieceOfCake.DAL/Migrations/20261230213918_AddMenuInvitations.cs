using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261230213918_AddMenuInvitations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MenuInvitation",
            columns: table => new
            {
                Place = table.Column<int>(type: "int", nullable: false),
                MenuId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CodeHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuInvitation", x => new { x.MenuId, x.Place });
                table.ForeignKey(
                    name: "FK_MenuInvitation_Menus_MenuId",
                    column: x => x.MenuId,
                    principalTable: "Menus",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MenuInvitation_CodeHash",
            table: "MenuInvitation",
            column: "CodeHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MenuInvitation");
    }
}
