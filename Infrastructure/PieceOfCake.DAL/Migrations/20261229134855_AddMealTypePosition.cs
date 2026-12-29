using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261229134855_AddMealTypePosition : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Position",
            table: "MealOfTheDayTypes",
            type: "int",
            nullable: false,
            defaultValue: 0);

        // Nobody has chosen an order yet. An editor can change it in the app.
        migrationBuilder.Sql("""
            WITH Numbered AS (
                SELECT Position, ROW_NUMBER() OVER (ORDER BY
                    CASE
                        WHEN Name IN (N'Breakfast', N'Закуска') THEN 1
                        WHEN Name IN (N'Lunch', N'Обяд') THEN 2
                        WHEN Name IN (N'Dinner', N'Вечеря') THEN 3
                        ELSE 4
                    END, Name) AS NewPosition
                FROM MealOfTheDayTypes)
            UPDATE Numbered SET Position = NewPosition;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Position",
            table: "MealOfTheDayTypes");
    }
}
