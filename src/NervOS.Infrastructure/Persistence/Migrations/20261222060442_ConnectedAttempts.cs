using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NervOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConnectedAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ExternalId",
                table: "Tasks",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "Tasks");
        }
    }
}
