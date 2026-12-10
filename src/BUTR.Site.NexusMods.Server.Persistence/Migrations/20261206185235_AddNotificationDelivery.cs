using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notification_delivery",
                schema: "user",
                columns: table => new
                {
                    delivery_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<int>(type: "integer", nullable: false),
                    notification_type = table.Column<int>(type: "integer", nullable: false),
                    subject = table.Column<string>(type: "text", nullable: false),
                    body = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    date_of_next_attempt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    date_of_last_attempt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_delivery", x => x.delivery_id);
                    table.CheckConstraint("CK_notification_delivery_notification_type_Enum", "notification_type BETWEEN 0 AND 8");
                    table.CheckConstraint("CK_notification_delivery_status_Enum", "status BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_notification_delivery_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notification_delivery_status_date_of_creation",
                schema: "user",
                table: "notification_delivery",
                columns: new[] { "status", "date_of_creation" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_delivery_status_date_of_next_attempt",
                schema: "user",
                table: "notification_delivery",
                columns: new[] { "status", "date_of_next_attempt" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_delivery_user_id",
                schema: "user",
                table: "notification_delivery",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notification_delivery",
                schema: "user");
        }
    }
}