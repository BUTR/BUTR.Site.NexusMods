using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PurgeGitHubLinksForNumericIdReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // One-time reset: GitHub listings are now keyed on the immutable numeric repo id instead of
            // "owner/repo". Rather than rewrite existing keys (which would require dropping/recreating the
            // mod_listing foreign keys), drop every GitHub-provider row so users re-link and the new links
            // are stored with numeric ids. mod_provider_type = 3 is ModProviderType.GitHubRepository.
            // Deletes run child → parent so they succeed regardless of ON DELETE behaviour.
            migrationBuilder.Sql("""
                DELETE FROM "crash_report"."crash_report_to_module" WHERE "mod_provider_type" = 3;
                DELETE FROM "statistics"."crash_report_per_day"     WHERE "mod_provider_type" = 3;
                DELETE FROM "statistics"."crash_report_per_month"   WHERE "mod_provider_type" = 3;
                DELETE FROM "mod"."mod_processed_file"              WHERE "mod_provider_type" = 3;
                DELETE FROM "mod"."mod_to_release"                  WHERE "mod_provider_type" = 3;
                DELETE FROM "mod"."mod_linked_module"               WHERE "mod_provider_type" = 3;
                DELETE FROM "mod"."mod_user_linked_mod"             WHERE "mod_provider_type" = 3;
                DELETE FROM "user"."integration_linked_listing"     WHERE "mod_provider_type" = 3;
                DELETE FROM "mod"."mod_listing"                     WHERE "mod_provider_type" = 3;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Irreversible: the dropped GitHub links cannot be reconstructed. Users re-link to restore them.
        }
    }
}