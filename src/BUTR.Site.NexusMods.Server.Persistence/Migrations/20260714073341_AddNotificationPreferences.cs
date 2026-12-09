using Microsoft.EntityFrameworkCore.Migrations;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "discord_notification_mode",
                schema: "user",
                table: "user",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "discord_webhook_url",
                schema: "user",
                table: "user",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "notification_preference",
                schema: "user",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_type = table.Column<int>(type: "integer", nullable: false),
                    channels = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_preference", x => new { x.user_id, x.notification_type });
                    table.CheckConstraint("CK_notification_preference_notification_type_Enum", "notification_type BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_notification_preference_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_user_discord_notification_mode_Enum",
                schema: "user",
                table: "user",
                sql: "discord_notification_mode IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notification_preference",
                schema: "user");

            migrationBuilder.DropCheckConstraint(
                name: "CK_user_discord_notification_mode_Enum",
                schema: "user",
                table: "user");

            migrationBuilder.DropColumn(
                name: "discord_notification_mode",
                schema: "user",
                table: "user");

            migrationBuilder.DropColumn(
                name: "discord_webhook_url",
                schema: "user",
                table: "user");
        }
    }
}