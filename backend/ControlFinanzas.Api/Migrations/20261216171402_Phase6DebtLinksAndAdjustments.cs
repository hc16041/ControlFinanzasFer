using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlFinanzas.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase6DebtLinksAndAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DebtId",
                table: "recurring_rules",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MovementId",
                table: "debt_payments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "debt_adjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DebtId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    PreviousCapital = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    PreviousAccruedInterest = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    NewCapital = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    NewAccruedInterest = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_adjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_debt_adjustments_debts_DebtId",
                        column: x => x.DebtId,
                        principalTable: "debts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_recurring_rules_DebtId",
                table: "recurring_rules",
                column: "DebtId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_payments_MovementId",
                table: "debt_payments",
                column: "MovementId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_adjustments_Date",
                table: "debt_adjustments",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_debt_adjustments_DebtId",
                table: "debt_adjustments",
                column: "DebtId");

            migrationBuilder.AddForeignKey(
                name: "FK_debt_payments_transactions_MovementId",
                table: "debt_payments",
                column: "MovementId",
                principalTable: "transactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_recurring_rules_debts_DebtId",
                table: "recurring_rules",
                column: "DebtId",
                principalTable: "debts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_debt_payments_transactions_MovementId",
                table: "debt_payments");

            migrationBuilder.DropForeignKey(
                name: "FK_recurring_rules_debts_DebtId",
                table: "recurring_rules");

            migrationBuilder.DropTable(
                name: "debt_adjustments");

            migrationBuilder.DropIndex(
                name: "IX_recurring_rules_DebtId",
                table: "recurring_rules");

            migrationBuilder.DropIndex(
                name: "IX_debt_payments_MovementId",
                table: "debt_payments");

            migrationBuilder.DropColumn(
                name: "DebtId",
                table: "recurring_rules");

            migrationBuilder.DropColumn(
                name: "MovementId",
                table: "debt_payments");
        }
    }
}
