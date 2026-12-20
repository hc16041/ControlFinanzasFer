using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlFinanzas.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCardPurchases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "card_purchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CardId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Category = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    ReturnRate = table.Column<decimal>(type: "TEXT", precision: 8, scale: 2, nullable: false),
                    Savings = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    CapAmount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    CountsTowardCap = table.Column<bool>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_card_purchases", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_card_purchases_CardId",
                table: "card_purchases",
                column: "CardId");

            migrationBuilder.CreateIndex(
                name: "IX_card_purchases_Date",
                table: "card_purchases",
                column: "Date");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "card_purchases");
        }
    }
}
