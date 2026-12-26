using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261226181321_AddMenuPersonNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_MenuPerson_UserId_MenuId",
            table: "MenuPerson");

        migrationBuilder.AlterColumn<Guid>(
            name: "UserId",
            table: "MenuPerson",
            type: "uniqueidentifier",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier");

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "MenuPerson",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_MenuPerson_UserId_MenuId",
            table: "MenuPerson",
            columns: new[] { "UserId", "MenuId" },
            unique: true,
            filter: "[UserId] IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_MenuPerson_UserOrName",
            table: "MenuPerson",
            sql: "([UserId] IS NULL AND [Name] IS NOT NULL) OR ([UserId] IS NOT NULL AND [Name] IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_MenuPerson_UserId_MenuId",
            table: "MenuPerson");

        migrationBuilder.DropCheckConstraint(
            name: "CK_MenuPerson_UserOrName",
            table: "MenuPerson");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "MenuPerson");

        migrationBuilder.AlterColumn<Guid>(
            name: "UserId",
            table: "MenuPerson",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_MenuPerson_UserId_MenuId",
            table: "MenuPerson",
            columns: new[] { "UserId", "MenuId" },
            unique: true);
    }
}
