using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropUnreadableProviderScopedAutocompleteSets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // These sets were rebuilt hourly but could never be read: the lookup derives its key from
            // the property alone, so no request could name a `…ModuleId:{Provider}` set. The rebuild is
            // gone (UpdateLinkedModuleIdsModsCommandHandler), which would otherwise leave these rows
            // behind with nothing maintaining them. The table is a rebuildable cache, so deleting is safe.
            migrationBuilder.Sql("""
                DELETE FROM autocomplete.autocomplete
                WHERE type LIKE 'ModLinkedModuleEntity.ModuleId:%';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to restore: the rows are derived data and had no reader.
        }
    }
}