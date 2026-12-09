using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ForceTokenRemintForExistingUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // One-time heal: MetadataVersion was introduced defaulting to 0, but integrations/roles linked
            // before it existed never bumped it — so outstanding tokens (version 0) match the DB (0) and the
            // re-mint middleware would never refresh them. Bump every user once so their next request re-mints
            // with current metadata.
            migrationBuilder.Sql("""UPDATE "user"."user" SET "metadata_version" = "metadata_version" + 1;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}