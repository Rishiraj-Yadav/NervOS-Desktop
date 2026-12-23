using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NervOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StableAgentKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BuiltInKey",
                table: "Tasks",
                type: "TEXT",
                nullable: true);

            // Only the historical built-in labels are authoritative. Custom GUIDs
            // and unknown labels remain untouched. Key collisions abort the upgrade.
            migrationBuilder.Sql("""
                UPDATE Tasks SET BuiltInKey = CASE Agent
                    WHEN 'Writing Assistant' THEN 'builtin:writing'
                    WHEN 'Study Buddy' THEN 'builtin:study'
                    WHEN 'Document Assistant' THEN 'builtin:document'
                END WHERE AgentId IS NULL AND Agent IN ('Writing Assistant','Study Buddy','Document Assistant');

                UPDATE UsageDays SET Agent = CASE Agent
                    WHEN 'Writing Assistant' THEN 'builtin:writing'
                    WHEN 'Study Buddy' THEN 'builtin:study'
                    WHEN 'Document Assistant' THEN 'builtin:document'
                END WHERE Agent IN ('Writing Assistant','Study Buddy','Document Assistant');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE UsageDays SET Agent = CASE Agent
                    WHEN 'builtin:writing' THEN 'Writing Assistant'
                    WHEN 'builtin:study' THEN 'Study Buddy'
                    WHEN 'builtin:document' THEN 'Document Assistant'
                END WHERE Agent IN ('builtin:writing','builtin:study','builtin:document');
                """);
            migrationBuilder.DropColumn(
                name: "BuiltInKey",
                table: "Tasks");
        }
    }
}
