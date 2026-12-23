using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NervOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgentUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LimitsJson",
                table: "Preferences",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UsageDays",
                columns: table => new
                {
                    Day = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Agent = table.Column<string>(type: "TEXT", nullable: false),
                    Calls = table.Column<int>(type: "INTEGER", nullable: false),
                    Input = table.Column<long>(type: "INTEGER", nullable: false),
                    Output = table.Column<long>(type: "INTEGER", nullable: false),
                    MissingInput = table.Column<int>(type: "INTEGER", nullable: false),
                    MissingOutput = table.Column<int>(type: "INTEGER", nullable: false),
                    Usd = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnknownCost = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageDays", x => new { x.Day, x.Agent });
                });

            migrationBuilder.UpdateData(
                table: "Preferences",
                keyColumn: "Id",
                keyValue: 1,
                column: "LimitsJson",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UsageDays");

            migrationBuilder.DropColumn(
                name: "LimitsJson",
                table: "Preferences");
        }
    }
}
