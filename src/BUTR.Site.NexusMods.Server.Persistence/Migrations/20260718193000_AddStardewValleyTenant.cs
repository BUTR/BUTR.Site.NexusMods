using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStardewValleyTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "tenant",
                table: "tenant",
                columns: new[] { "id", "name" },
                values: new object[] { (byte) 3, "Stardew Valley" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "tenant",
                table: "tenant",
                keyColumn: "id",
                keyValue: (byte) 3);
        }
    }
}