using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddModuleDistributionNotificationType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference");

            migrationBuilder.AddCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference",
                sql: "notification_type BETWEEN 0 AND 6");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference");

            migrationBuilder.AddCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference",
                sql: "notification_type BETWEEN 0 AND 5");
        }
    }
}