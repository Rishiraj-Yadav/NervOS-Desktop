using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NervOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QueueLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "QueueOrder",
                table: "Tasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "MuteNotifications",
                table: "Preferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "QuitOnClose",
                table: "Preferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TrayExplained",
                table: "Preferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "Preferences",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "MuteNotifications", "QuitOnClose", "TrayExplained" },
                values: new object[] { false, false, false });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_Stage_QueueOrder",
                table: "Tasks",
                columns: new[] { "Stage", "QueueOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tasks_Stage_QueueOrder",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "QueueOrder",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "MuteNotifications",
                table: "Preferences");

            migrationBuilder.DropColumn(
                name: "QuitOnClose",
                table: "Preferences");

            migrationBuilder.DropColumn(
                name: "TrayExplained",
                table: "Preferences");
        }
    }
}
