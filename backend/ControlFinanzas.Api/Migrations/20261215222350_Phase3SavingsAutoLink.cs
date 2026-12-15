using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlFinanzas.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase3SavingsAutoLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MovementId",
                table: "savings_goal_movements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_savings_goal_movements_MovementId",
                table: "savings_goal_movements",
                column: "MovementId");

            // Historical savings entries/withdrawals were two-sided transfers.
            // Convert them to standalone savings movements so the counterpart account
            // is no longer debited/credited (Ahorro entries no longer require an account).
            migrationBuilder.Sql("""
                UPDATE transactions
                SET Type = 'Savings', FromAccountId = NULL
                WHERE Type = 'Transfer'
                  AND FromAccountId IS NOT NULL
                  AND ToAccountId = (SELECT Id FROM accounts WHERE Type = 'Savings' LIMIT 1);
                """);

            migrationBuilder.Sql("""
                UPDATE transactions
                SET Type = 'Savings', ToAccountId = NULL
                WHERE Type = 'Transfer'
                  AND ToAccountId IS NOT NULL
                  AND FromAccountId = (SELECT Id FROM accounts WHERE Type = 'Savings' LIMIT 1);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_savings_goal_movements_MovementId",
                table: "savings_goal_movements");

            migrationBuilder.DropColumn(
                name: "MovementId",
                table: "savings_goal_movements");
        }
    }
}
