using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NervOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Preferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Theme = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preferences", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Preferences",
                columns: new[] { "Id", "Theme" },
                values: new object[] { 1, "Light" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Preferences");
        }
    }
}
