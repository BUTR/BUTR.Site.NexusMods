using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <summary>
    /// Data-preserving remodel: ModEntity gains a surrogate GUID PK, the provider identity moves to a
    /// new mod.mod_listing table, and all listing-keyed children re-target the listing.
    ///
    /// Wrapper mod GUIDs are computed with uuid_generate_v5 over the SAME namespace + name string as
    /// Domain.Utils.DeterministicGuid ("{tenant}|{providerType}|{providerModId}"), so the scanner's
    /// insert-or-ignore provisioning stays consistent with the rows this migration backfills.
    ///
    /// FORWARD-ONLY: provider identity is folded into mod_listing and mod.mod is re-keyed. Roll back by
    /// restoring a backup taken before this migration. Requires the uuid-ossp extension.
    /// </summary>
    public partial class ModRemodel : Migration
    {
        private const string Ns = "b8b5f3a2-6d0e-4e7a-9f1c-2d3e4f5a6b7c";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // UUIDv5 generator matching Domain.Utils.DeterministicGuid.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS \"uuid-ossp\";");

            // 1. Drop the FKs that point child tables at the old provider-keyed mod.mod.
            migrationBuilder.DropForeignKey(
                name: "FK_crash_report_to_module_mod_tenant_mod_provider_type_mod_id",
                schema: "crash_report",
                table: "crash_report_to_module");
            migrationBuilder.DropForeignKey(
                name: "FK_mod_linked_module_mod_tenant_mod_provider_type_mod_id",
                schema: "mod",
                table: "mod_linked_module");
            migrationBuilder.DropForeignKey(
                name: "FK_mod_to_release_mod_tenant_mod_provider_type_mod_id",
                schema: "mod",
                table: "mod_to_release");
            migrationBuilder.DropForeignKey(
                name: "FK_mod_user_linked_mod_mod_tenant_mod_provider_type_mod_id",
                schema: "mod",
                table: "mod_user_linked_mod");
            migrationBuilder.DropForeignKey(
                name: "FK_user_linked_mod_mod_tenant_mod_provider_type_mod_id",
                schema: "user",
                table: "user_linked_mod");

            // 2. Drop the old keys/indexes/checks on the tables being re-keyed.
            migrationBuilder.DropPrimaryKey(name: "PK_user_linked_mod", schema: "user", table: "user_linked_mod");
            migrationBuilder.DropIndex(name: "IX_user_linked_mod_tenant_mod_provider_type_mod_id", schema: "user", table: "user_linked_mod");
            migrationBuilder.DropIndex(name: "IX_user_linked_mod_tenant_user_id_mod_provider_type_mod_id", schema: "user", table: "user_linked_mod");
            migrationBuilder.DropCheckConstraint(name: "CK_user_linked_mod_mod_provider_type_Enum", schema: "user", table: "user_linked_mod");
            migrationBuilder.DropPrimaryKey(name: "PK_mod", schema: "mod", table: "mod");
            migrationBuilder.DropCheckConstraint(name: "CK_mod_mod_provider_type_Enum", schema: "mod", table: "mod");

            // 3. Display-key sequence.
            migrationBuilder.CreateSequence(name: "mod_display_id_seq", schema: "mod");

            // 4. Stage the surrogate id + display id on mod.mod, and normalize the name to varchar(512).
            migrationBuilder.Sql($@"
ALTER TABLE mod.mod ADD COLUMN surrogate_id uuid;
ALTER TABLE mod.mod ADD COLUMN mod_display_id bigint;
UPDATE mod.mod SET
    surrogate_id   = uuid_generate_v5('{Ns}'::uuid, tenant::text || '|' || mod_provider_type::text || '|' || mod_id),
    mod_display_id = nextval('mod.mod_display_id_seq'),
    name           = left(coalesce(name, ''), 512);");

            // 5. Create mod.mod_listing (FK to mod.mod added after the re-key) and backfill one listing
            //    per existing mod row. Existing rows were all scanner/building-block created => BySystem.
            migrationBuilder.Sql(@"
CREATE TABLE mod.mod_listing (
    tenant smallint NOT NULL,
    mod_provider_type integer NOT NULL,
    provider_mod_id character varying(64) COLLATE ""natural"" NOT NULL,
    mod_id uuid NOT NULL,
    link_type integer NOT NULL,
    name character varying(512) COLLATE ""natural"" NOT NULL,
    date_of_creation timestamp with time zone NOT NULL DEFAULT now(),
    date_of_update timestamp with time zone NULL,
    CONSTRAINT ""PK_mod_listing"" PRIMARY KEY (tenant, mod_provider_type, provider_mod_id),
    CONSTRAINT ""CK_mod_listing_link_type_Enum"" CHECK (link_type BETWEEN 1 AND 4),
    CONSTRAINT ""CK_mod_listing_mod_provider_type_Enum"" CHECK (mod_provider_type BETWEEN 0 AND 3),
    CONSTRAINT ""FK_mod_listing_tenant_tenant"" FOREIGN KEY (tenant) REFERENCES tenant.tenant (id) ON DELETE CASCADE
);
INSERT INTO mod.mod_listing (tenant, mod_provider_type, provider_mod_id, mod_id, link_type, name, date_of_creation)
SELECT tenant, mod_provider_type, mod_id, surrogate_id, 4, name, now() FROM mod.mod;");

            // 6. Re-key mod.mod to the surrogate GUID; drop the provider identity columns.
            migrationBuilder.Sql(@"
ALTER TABLE mod.mod DROP COLUMN mod_provider_type;
ALTER TABLE mod.mod DROP COLUMN mod_id;
ALTER TABLE mod.mod RENAME COLUMN surrogate_id TO mod_id;
ALTER TABLE mod.mod
    ALTER COLUMN mod_id SET NOT NULL,
    ALTER COLUMN mod_display_id SET NOT NULL,
    ALTER COLUMN mod_display_id SET DEFAULT nextval('mod.mod_display_id_seq'),
    ALTER COLUMN name TYPE character varying(512) COLLATE ""natural"",
    ALTER COLUMN name SET DEFAULT '',
    ALTER COLUMN name SET NOT NULL;");

            migrationBuilder.AddPrimaryKey(name: "PK_mod", schema: "mod", table: "mod", columns: new[] { "tenant", "mod_id" });
            migrationBuilder.CreateIndex(name: "IX_mod_tenant_mod_display_id", schema: "mod", table: "mod", columns: new[] { "tenant", "mod_display_id" }, unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing",
                columns: new[] { "tenant", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod",
                principalColumns: new[] { "tenant", "mod_id" },
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.CreateIndex(name: "IX_mod_listing_tenant_mod_id", schema: "mod", table: "mod_listing", columns: new[] { "tenant", "mod_id" });

            // 7. Re-key user.user_linked_mod from provider identity to the surrogate GUID (same formula).
            migrationBuilder.Sql($@"
ALTER TABLE ""user"".user_linked_mod ADD COLUMN surrogate_mod_id uuid;
UPDATE ""user"".user_linked_mod SET
    surrogate_mod_id = uuid_generate_v5('{Ns}'::uuid, tenant::text || '|' || mod_provider_type::text || '|' || mod_id);
ALTER TABLE ""user"".user_linked_mod DROP COLUMN mod_provider_type;
ALTER TABLE ""user"".user_linked_mod DROP COLUMN mod_id;
ALTER TABLE ""user"".user_linked_mod RENAME COLUMN surrogate_mod_id TO mod_id;
ALTER TABLE ""user"".user_linked_mod ALTER COLUMN mod_id SET NOT NULL;");

            migrationBuilder.AddPrimaryKey(name: "PK_user_linked_mod", schema: "user", table: "user_linked_mod", columns: new[] { "tenant", "user_id", "mod_id", "link_type" });
            migrationBuilder.CreateIndex(name: "IX_user_linked_mod_tenant_mod_id", schema: "user", table: "user_linked_mod", columns: new[] { "tenant", "mod_id" });
            migrationBuilder.CreateIndex(name: "IX_user_linked_mod_tenant_user_id_mod_id", schema: "user", table: "user_linked_mod", columns: new[] { "tenant", "user_id", "mod_id" });
            migrationBuilder.AddForeignKey(
                name: "FK_user_linked_mod_mod_tenant_mod_id",
                schema: "user",
                table: "user_linked_mod",
                columns: new[] { "tenant", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod",
                principalColumns: new[] { "tenant", "mod_id" },
                onDelete: ReferentialAction.Cascade);

            // 8. Re-target the listing-keyed children at mod_listing (their columns are unchanged and
            //    already match mod_listing's key, so no data moves — only the FK target).
            migrationBuilder.AddForeignKey(
                name: "FK_crash_report_to_module_mod_listing_tenant_mod_provider_type~",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "mod_provider_type", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod_listing",
                principalColumns: new[] { "tenant", "mod_provider_type", "provider_mod_id" });
            migrationBuilder.AddForeignKey(
                name: "FK_mod_linked_module_mod_listing_tenant_mod_provider_type_mod_~",
                schema: "mod",
                table: "mod_linked_module",
                columns: new[] { "tenant", "mod_provider_type", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod_listing",
                principalColumns: new[] { "tenant", "mod_provider_type", "provider_mod_id" },
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(
                name: "FK_mod_to_release_mod_listing_tenant_mod_provider_type_mod_id",
                schema: "mod",
                table: "mod_to_release",
                columns: new[] { "tenant", "mod_provider_type", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod_listing",
                principalColumns: new[] { "tenant", "mod_provider_type", "provider_mod_id" },
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(
                name: "FK_mod_user_linked_mod_mod_listing_tenant_mod_provider_type_mo~",
                schema: "mod",
                table: "mod_user_linked_mod",
                columns: new[] { "tenant", "mod_provider_type", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod_listing",
                principalColumns: new[] { "tenant", "mod_provider_type", "provider_mod_id" },
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException(
                "ModRemodel is a forward-only data migration: the provider identity is folded into " +
                "mod.mod_listing and mod.mod is re-keyed to a surrogate GUID. To roll back, restore a " +
                "database backup taken before this migration was applied.");
    }
}