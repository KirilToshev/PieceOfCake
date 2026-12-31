using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261231153254_AddDishPictures : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DishPictures",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UploaderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UploadedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Size = table.Column<int>(type: "int", nullable: false),
                DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Position = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DishPictures", x => x.Id);
                table.ForeignKey(
                    name: "FK_DishPictures_AspNetUsers_UploaderId",
                    column: x => x.UploaderId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_DishPictures_Dishes_DishId",
                    column: x => x.DishId,
                    principalTable: "Dishes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DishPictureContents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Large = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                Small = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DishPictureContents", x => x.Id);
                table.ForeignKey(
                    name: "FK_DishPictureContents_DishPictures_Id",
                    column: x => x.Id,
                    principalTable: "DishPictures",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DishPictures_DishId",
            table: "DishPictures",
            column: "DishId");

        migrationBuilder.CreateIndex(
            name: "IX_DishPictures_UploaderId",
            table: "DishPictures",
            column: "UploaderId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DishPictureContents");

        migrationBuilder.DropTable(
            name: "DishPictures");
    }
}
