using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlFinanzas.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase2CalendarReportsGoals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "OccurrenceDate",
                table: "transactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecurringRuleId",
                table: "transactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "recurring_rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    CategoryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AccountId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DaysCsv = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    WeekdaysCsv = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recurring_rules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_recurring_rules_accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recurring_rules_categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "savings_goals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    TargetAmount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    TargetDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_savings_goals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "savings_goal_movements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GoalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_savings_goal_movements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_savings_goal_movements_savings_goals_GoalId",
                        column: x => x.GoalId,
                        principalTable: "savings_goals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_transactions_RecurringRuleId",
                table: "transactions",
                column: "RecurringRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_rules_AccountId",
                table: "recurring_rules",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_rules_CategoryId",
                table: "recurring_rules",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_savings_goal_movements_GoalId",
                table: "savings_goal_movements",
                column: "GoalId");

            migrationBuilder.AddForeignKey(
                name: "FK_transactions_recurring_rules_RecurringRuleId",
                table: "transactions",
                column: "RecurringRuleId",
                principalTable: "recurring_rules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_transactions_recurring_rules_RecurringRuleId",
                table: "transactions");

            migrationBuilder.DropTable(
                name: "recurring_rules");

            migrationBuilder.DropTable(
                name: "savings_goal_movements");

            migrationBuilder.DropTable(
                name: "savings_goals");

            migrationBuilder.DropIndex(
                name: "IX_transactions_RecurringRuleId",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "OccurrenceDate",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "RecurringRuleId",
                table: "transactions");
        }
    }
}
