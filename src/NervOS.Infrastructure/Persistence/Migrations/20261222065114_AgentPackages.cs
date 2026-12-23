using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NervOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgentPackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PackageJson",
                table: "Agents",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PackageJson",
                table: "Agents");
        }
    }
}
