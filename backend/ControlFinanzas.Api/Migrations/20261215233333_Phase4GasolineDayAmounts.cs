using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlFinanzas.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase4GasolineDayAmounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DayAmountsJson",
                table: "recurring_rules",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE recurring_rules
                SET Amount = 98.9,
                    DayAmountsJson = '[{"Day":9,"GrossAmount":35,"Discount":2.1},{"Day":20,"GrossAmount":40,"Discount":4},{"Day":25,"GrossAmount":40,"Discount":10}]'
                WHERE Name = 'Gasolina'
                  AND DaysCsv = '9,20,25'
                  AND WeekdaysCsv IS NULL
                  AND DayAmountsJson IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE recurring_rules
                SET Amount = 100
                WHERE Name = 'Gasolina'
                  AND DaysCsv = '9,20,25'
                  AND DayAmountsJson = '[{"Day":9,"GrossAmount":35,"Discount":2.1},{"Day":20,"GrossAmount":40,"Discount":4},{"Day":25,"GrossAmount":40,"Discount":10}]';
                """);

            migrationBuilder.DropColumn(
                name: "DayAmountsJson",
                table: "recurring_rules");
        }
    }
}
