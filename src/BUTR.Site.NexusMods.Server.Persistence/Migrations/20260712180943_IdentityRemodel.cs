using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <summary>
    /// Identity remodel (BACKEND_API_PLAN §11), hand-written to be data-preserving. Forward-only.
    ///
    /// 1. user.integration re-keys PK to (integration_type, integration_id) — the external identity
    ///    IS the identity; user_id becomes a re-pointable FK with a unique (user_id, integration_type)
    ///    index. Duplicate identities (possible via the old HasIntegration Steam-hardcode bug) are
    ///    deduped keep-oldest first.
    /// 2. user.user_owned_tenant re-keys from (user_id, integration_type) to
    ///    (tenant, integration_type, integration_id) — provider-derived, follows the identity. The old
    ///    PK also wrongly capped it at one tenant per user+type; the new one fixes that going forward.
    /// 3. New user.integration_linked_listing (provider-truth mod ownership, integration ↔ listing).
    ///    Backfilled from user.user_linked_mod ByOwner/ByAPIConfirmation (2/3) rows expanded over the
    ///    mod's listings matched to the owner's integration of the corresponding type
    ///    (NexusModsMod→NexusMods, SteamWorkshopItem→Steam, GitHubRepository→GitHub); migrated rows are
    ///    deleted, unmatched owner rows degrade to account-level ByStaff (1).
    /// </summary>
    public partial class IdentityRemodel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_user_owned_tenant_user_user_id",
                schema: "user",
                table: "user_owned_tenant");

            migrationBuilder.DropPrimaryKey(
                name: "PK_user_owned_tenant",
                schema: "user",
                table: "user_owned_tenant");

            migrationBuilder.DropIndex(
                name: "IX_user_owned_tenant_tenant",
                schema: "user",
                table: "user_owned_tenant");

            migrationBuilder.DropPrimaryKey(
                name: "PK_integration",
                schema: "user",
                table: "integration");

            // Dedupe external identities before they become the PK: the pre-fix HasIntegration
            // hardcoded Steam, so non-Steam registrations never detected duplicates. Keep the oldest.
            migrationBuilder.Sql(@"
                DELETE FROM ""user"".integration i
                USING ""user"".integration j
                WHERE i.integration_type = j.integration_type
                  AND i.integration_id = j.integration_id
                  AND (j.created_at < i.created_at OR (j.created_at = i.created_at AND j.user_id < i.user_id));
            ");

            migrationBuilder.AddPrimaryKey(
                name: "PK_integration",
                schema: "user",
                table: "integration",
                columns: new[] { "integration_type", "integration_id" });

            migrationBuilder.CreateIndex(
                name: "IX_integration_user_id_integration_type",
                schema: "user",
                table: "integration",
                columns: new[] { "user_id", "integration_type" },
                unique: true);

            // user_owned_tenant: map user_id → the user's integration of the row's type, THEN drop
            // user_id. Rows whose user no longer has that integration (deduped away above) are stale
            // provider-derived data and are dropped with it.
            migrationBuilder.AddColumn<string>(
                name: "integration_id",
                schema: "user",
                table: "user_owned_tenant",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                collation: "natural");

            migrationBuilder.Sql(@"
                UPDATE ""user"".user_owned_tenant uot
                SET integration_id = i.integration_id
                FROM ""user"".integration i
                WHERE i.user_id = uot.user_id AND i.integration_type = uot.integration_type;

                DELETE FROM ""user"".user_owned_tenant WHERE integration_id IS NULL;
            ");

            migrationBuilder.AlterColumn<string>(
                name: "integration_id",
                schema: "user",
                table: "user_owned_tenant",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true,
                oldCollation: "natural");

            migrationBuilder.DropColumn(
                name: "user_id",
                schema: "user",
                table: "user_owned_tenant");

            migrationBuilder.AddPrimaryKey(
                name: "PK_user_owned_tenant",
                schema: "user",
                table: "user_owned_tenant",
                columns: new[] { "tenant", "integration_type", "integration_id" });

            migrationBuilder.CreateTable(
                name: "integration_linked_listing",
                schema: "user",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    integration_type = table.Column<int>(type: "integer", nullable: false),
                    integration_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false, collation: "natural"),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    provider_mod_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "natural"),
                    link_type = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_integration_linked_listing", x => new { x.tenant, x.integration_type, x.integration_id, x.mod_provider_type, x.provider_mod_id, x.link_type });
                    table.CheckConstraint("CK_integration_linked_listing_integration_type_Enum", "integration_type BETWEEN 0 AND 5");
                    table.CheckConstraint("CK_integration_linked_listing_link_type_Enum", "link_type BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_integration_linked_listing_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_integration_linked_listing_integration_integration_type_int~",
                        columns: x => new { x.integration_type, x.integration_id },
                        principalSchema: "user",
                        principalTable: "integration",
                        principalColumns: new[] { "integration_type", "integration_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_integration_linked_listing_mod_listing_tenant_mod_provider_~",
                        columns: x => new { x.tenant, x.mod_provider_type, x.provider_mod_id },
                        principalSchema: "mod",
                        principalTable: "mod_listing",
                        principalColumns: new[] { "tenant", "mod_provider_type", "provider_mod_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_integration_linked_listing_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_integration_linked_listing_integration_type_integration_id",
                schema: "user",
                table: "integration_linked_listing",
                columns: new[] { "integration_type", "integration_id" });

            migrationBuilder.CreateIndex(
                name: "IX_integration_linked_listing_tenant_mod_provider_type_provide~",
                schema: "user",
                table: "integration_linked_listing",
                columns: new[] { "tenant", "mod_provider_type", "provider_mod_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_user_owned_tenant_integration_integration_type_integration_~",
                schema: "user",
                table: "user_owned_tenant",
                columns: new[] { "integration_type", "integration_id" },
                principalSchema: "user",
                principalTable: "integration",
                principalColumns: new[] { "integration_type", "integration_id" },
                onDelete: ReferentialAction.Cascade);

            // Backfill provider-truth ownership: ByOwner (2) / ByAPIConfirmation (3) mod links expand
            // over the mod's listings, matched to the owner's integration of the corresponding type.
            // ModProviderType→IntegrationType: NexusModsMod(1)→NexusMods(1), SteamWorkshopItem(2)→Steam(4),
            // GitHubRepository(3)→GitHub(5).
            migrationBuilder.Sql(@"
                INSERT INTO ""user"".integration_linked_listing
                    (tenant, integration_type, integration_id, mod_provider_type, provider_mod_id, link_type, created_by, date_of_creation)
                SELECT l.tenant, i.integration_type, i.integration_id, l.mod_provider_type, l.provider_mod_id, ulm.link_type, ulm.created_by, ulm.date_of_creation
                FROM ""user"".user_linked_mod ulm
                JOIN mod.mod_listing l ON l.tenant = ulm.tenant AND l.mod_id = ulm.mod_id
                JOIN ""user"".integration i ON i.user_id = ulm.user_id
                    AND i.integration_type = CASE l.mod_provider_type WHEN 1 THEN 1 WHEN 2 THEN 4 WHEN 3 THEN 5 END
                WHERE ulm.link_type IN (2, 3)
                ON CONFLICT DO NOTHING;
            ");

            // Delete the migrated account-level rows; owner rows with no matching integration (should
            // not exist — the verifier required it) degrade to account-level ByStaff (1), deduped first.
            migrationBuilder.Sql(@"
                DELETE FROM ""user"".user_linked_mod ulm
                WHERE ulm.link_type IN (2, 3)
                  AND EXISTS (
                      SELECT 1 FROM mod.mod_listing l
                      JOIN ""user"".integration i ON i.user_id = ulm.user_id
                          AND i.integration_type = CASE l.mod_provider_type WHEN 1 THEN 1 WHEN 2 THEN 4 WHEN 3 THEN 5 END
                      WHERE l.tenant = ulm.tenant AND l.mod_id = ulm.mod_id
                  );

                DELETE FROM ""user"".user_linked_mod ulm
                WHERE ulm.link_type IN (2, 3)
                  AND EXISTS (
                      SELECT 1 FROM ""user"".user_linked_mod x
                      WHERE x.tenant = ulm.tenant AND x.user_id = ulm.user_id AND x.mod_id = ulm.mod_id AND x.link_type = 1
                  );

                DELETE FROM ""user"".user_linked_mod ulm
                WHERE ulm.link_type = 3
                  AND EXISTS (
                      SELECT 1 FROM ""user"".user_linked_mod x
                      WHERE x.tenant = ulm.tenant AND x.user_id = ulm.user_id AND x.mod_id = ulm.mod_id AND x.link_type = 2
                  );

                UPDATE ""user"".user_linked_mod SET link_type = 1 WHERE link_type IN (2, 3);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException(
                "IdentityRemodel is forward-only: it dedupes identities and moves ownership rows between tables; reversing would lose data.");
    }
}