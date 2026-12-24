using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261224135400_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Dishes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: false),
                ServingSize = table.Column<byte>(type: "tinyint", nullable: false),
                DishState = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Dishes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MealOfTheDayTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MealOfTheDayTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MeasureUnits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MeasureUnits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Menus",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                NumberOfPeople = table.Column<int>(type: "int", nullable: false),
                Type = table.Column<int>(type: "int", nullable: false),
                Calendar = table.Column<string>(type: "nvarchar(max)", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Menus", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Products",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DishMealOfTheDayType",
            columns: table => new
            {
                DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MealOfTheDayTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DishMealOfTheDayType", x => new { x.DishId, x.MealOfTheDayTypeId });
                table.ForeignKey(
                    name: "FK_DishMealOfTheDayType_Dishes_DishId",
                    column: x => x.DishId,
                    principalTable: "Dishes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DishMealOfTheDayType_MealOfTheDayTypes_MealOfTheDayTypeId",
                    column: x => x.MealOfTheDayTypeId,
                    principalTable: "MealOfTheDayTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MenuDish",
            columns: table => new
            {
                DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MenuId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuDish", x => new { x.DishId, x.MenuId });
                table.ForeignKey(
                    name: "FK_MenuDish_Dishes_DishId",
                    column: x => x.DishId,
                    principalTable: "Dishes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MenuDish_Menus_MenuId",
                    column: x => x.MenuId,
                    principalTable: "Menus",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MenuMealOfTheDayType",
            columns: table => new
            {
                MealOfTheDayTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MenuId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuMealOfTheDayType", x => new { x.MealOfTheDayTypeId, x.MenuId });
                table.ForeignKey(
                    name: "FK_MenuMealOfTheDayType_MealOfTheDayTypes_MealOfTheDayTypeId",
                    column: x => x.MealOfTheDayTypeId,
                    principalTable: "MealOfTheDayTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MenuMealOfTheDayType_Menus_MenuId",
                    column: x => x.MenuId,
                    principalTable: "Menus",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Ingredients",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Quantity = table.Column<float>(type: "real", nullable: false),
                MeasureUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Ingredients", x => x.Id);
                table.ForeignKey(
                    name: "FK_Ingredients_Dishes_DishId",
                    column: x => x.DishId,
                    principalTable: "Dishes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Ingredients_MeasureUnits_MeasureUnitId",
                    column: x => x.MeasureUnitId,
                    principalTable: "MeasureUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Ingredients_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DishMealOfTheDayType_MealOfTheDayTypeId",
            table: "DishMealOfTheDayType",
            column: "MealOfTheDayTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_Ingredients_DishId",
            table: "Ingredients",
            column: "DishId");

        migrationBuilder.CreateIndex(
            name: "IX_Ingredients_MeasureUnitId",
            table: "Ingredients",
            column: "MeasureUnitId");

        migrationBuilder.CreateIndex(
            name: "IX_Ingredients_ProductId",
            table: "Ingredients",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_MealOfTheDayTypes_Name",
            table: "MealOfTheDayTypes",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MeasureUnits_Name",
            table: "MeasureUnits",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MenuDish_MenuId",
            table: "MenuDish",
            column: "MenuId");

        migrationBuilder.CreateIndex(
            name: "IX_MenuMealOfTheDayType_MenuId",
            table: "MenuMealOfTheDayType",
            column: "MenuId");

        migrationBuilder.CreateIndex(
            name: "IX_Products_Name",
            table: "Products",
            column: "Name",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DishMealOfTheDayType");

        migrationBuilder.DropTable(
            name: "Ingredients");

        migrationBuilder.DropTable(
            name: "MenuDish");

        migrationBuilder.DropTable(
            name: "MenuMealOfTheDayType");

        migrationBuilder.DropTable(
            name: "MeasureUnits");

        migrationBuilder.DropTable(
            name: "Products");

        migrationBuilder.DropTable(
            name: "Dishes");

        migrationBuilder.DropTable(
            name: "MealOfTheDayTypes");

        migrationBuilder.DropTable(
            name: "Menus");
    }
}
