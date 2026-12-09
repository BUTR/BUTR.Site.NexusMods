using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImportOwnershipAsIntegrationLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Imports (Steam Workshop / Nexus Mods) used to record ownership as an account-level mod link
            // (user_linked_mod, link_type=3 ByAPIConfirmation) rather than an integration link on the listing. Those don't
            // cascade when the integration is disconnected, so imported mods lingered in "your mods" and were invisible to the
            // disconnect preview. Re-express each such link as an integration link on every listing of the mod, keyed on the
            // owner's current login identity for that listing's provider, then drop the account-level rows we converted.
            //
            // link_type 3 = ByAPIConfirmation (the only type imports produced; staff links use 1 and are left untouched).
            // provider -> integration type: NexusModsMod(1)->NexusMods(1), SteamWorkshopItem(2)->Steam(4), GitHubRepository(3)->GitHub(5).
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
                WHERE ulm.link_type = 3
                ON CONFLICT DO NOTHING;

                DELETE FROM "user".user_linked_mod ulm
                WHERE ulm.link_type = 3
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
            // Not reversible: once import ownership is expressed as integration links it is indistinguishable from links
            // created by the per-mod flow, so there is no safe way to pick which to fold back into account-level mod links.
            // Leaving the data in its integration-link form is harmless — "your mods" is computed from both shapes.
        }
    }
}