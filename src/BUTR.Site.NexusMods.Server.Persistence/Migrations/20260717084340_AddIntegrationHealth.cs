using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIntegrationHealth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference");

            migrationBuilder.AddColumn<Instant>(
                name: "invalidated_at",
                schema: "user",
                table: "integration",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Instant>(
                name: "last_validated_at",
                schema: "user",
                table: "integration",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference",
                sql: "notification_type BETWEEN 0 AND 7");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference");

            migrationBuilder.DropColumn(
                name: "invalidated_at",
                schema: "user",
                table: "integration");

            migrationBuilder.DropColumn(
                name: "last_validated_at",
                schema: "user",
                table: "integration");

            migrationBuilder.AddCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference",
                sql: "notification_type BETWEEN 0 AND 6");
        }
    }
}