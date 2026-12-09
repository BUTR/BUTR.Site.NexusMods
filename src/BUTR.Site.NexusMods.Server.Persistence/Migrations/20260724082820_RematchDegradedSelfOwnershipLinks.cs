using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RematchDegradedSelfOwnershipLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The IdentityRemodel migration degraded owner links it couldn't match to an integration at the time down to
            // account-level ByStaff (link_type=1). Now that those integrations exist, recover the self-owned ones: re-express
            // them as integration links on the mod's listings and drop the converted rows, so they behave like real ownership
            // (visible to / dissolved on disconnect) rather than lingering as account-level links.
            //
            // Scoped to SELF ownership (created_by = the owner, or null) so genuine staff assignments — an admin linking a mod
            // to another user, where created_by is the admin, not the target — are left untouched. New links use
            // link_type=3 (ByAPIConfirmation), the type owner links carry. provider -> integration type:
            // NexusModsMod(1)->NexusMods(1), SteamWorkshopItem(2)->Steam(4), GitHubRepository(3)->GitHub(5).
            migrationBuilder.Sql(
                """
                INSERT INTO "user".integration_linked_listing
                    (tenant, integration_type, integration_id, mod_provider_type, provider_mod_id, link_type, created_by, date_of_creation)
                SELECT DISTINCT
                    ulm.tenant, i.integration_type, i.integration_id, l.mod_provider_type, l.provider_mod_id,
                    3, ulm.user_id, COALESCE(ulm.date_of_creation, now())
                FROM "user".user_linked_mod ulm
                JOIN mod.mod_listing l
                    ON l.tenant = ulm.tenant AND l.mod_id = ulm.mod_id
                JOIN "user".integration i
                    ON i.user_id = ulm.user_id
                    AND i.integration_type = CASE l.mod_provider_type WHEN 1 THEN 1 WHEN 2 THEN 4 WHEN 3 THEN 5 END
                WHERE ulm.link_type = 1
                  AND (ulm.created_by = ulm.user_id OR ulm.created_by IS NULL)
                ON CONFLICT DO NOTHING;

                DELETE FROM "user".user_linked_mod ulm
                WHERE ulm.link_type = 1
                  AND (ulm.created_by = ulm.user_id OR ulm.created_by IS NULL)
                  AND EXISTS (
                      SELECT 1
                      FROM mod.mod_listing l
                      JOIN "user".integration i
                          ON i.user_id = ulm.user_id
                          AND i.integration_type = CASE l.mod_provider_type WHEN 1 THEN 1 WHEN 2 THEN 4 WHEN 3 THEN 5 END
                      WHERE l.tenant = ulm.tenant AND l.mod_id = ulm.mod_id
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Not reversible: recovered links are indistinguishable from other integration links, and the account-level rows
            // they replaced were themselves a lossy degrade of earlier owner links. Leaving the integration-link form is
            // harmless — "your mods" is computed from both shapes.
        }
    }
}