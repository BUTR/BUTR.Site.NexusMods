using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ForceTokenRemintForProfileFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Username/email/email-confirmed are now baked into the token metadata. Tokens minted before this
            // deploy lack those fields, and their MetadataVersion still matches the DB — so the re-mint middleware
            // would never refresh them and the Profile screen would show blanks. Bump every user once to force a
            // re-mint on their next request.
            migrationBuilder.Sql("""UPDATE "user"."user" SET "metadata_version" = "metadata_version" + 1;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}