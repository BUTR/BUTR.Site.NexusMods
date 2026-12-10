using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventingTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference");

            migrationBuilder.EnsureSchema(
                name: "eventing");

            migrationBuilder.CreateTable(
                name: "api_key",
                schema: "eventing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    key_prefix = table.Column<string>(type: "text", nullable: false),
                    key_hash = table.Column<string>(type: "text", nullable: false),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    date_of_last_use = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    date_of_revocation = table.Column<Instant>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_key", x => x.id);
                    table.ForeignKey(
                        name: "FK_api_key_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "event",
                schema: "eventing",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    module_ids = table.Column<string[]>(type: "text[]", nullable: false),
                    mod_pairs = table.Column<string[]>(type: "text[]", nullable: false),
                    date_of_occurrence = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event", x => new { x.tenant, x.event_id });
                    table.ForeignKey(
                        name: "FK_event_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "webhook_subscription",
                schema: "eventing",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    secret = table.Column<string>(type: "text", nullable: false),
                    event_types = table.Column<string[]>(type: "text[]", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    consecutive_failures = table.Column<int>(type: "integer", nullable: false),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    date_of_update = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_webhook_subscription", x => new { x.tenant, x.subscription_id });
                    table.ForeignKey(
                        name: "FK_webhook_subscription_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_webhook_subscription_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "webhook_delivery",
                schema: "eventing",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    delivery_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    date_of_next_attempt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    date_of_last_attempt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_webhook_delivery", x => new { x.tenant, x.delivery_id });
                    table.CheckConstraint("CK_webhook_delivery_status_Enum", "status BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_webhook_delivery_event_tenant_event_id",
                        columns: x => new { x.tenant, x.event_id },
                        principalSchema: "eventing",
                        principalTable: "event",
                        principalColumns: new[] { "tenant", "event_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_webhook_delivery_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_webhook_delivery_webhook_subscription_tenant_subscription_id",
                        columns: x => new { x.tenant, x.subscription_id },
                        principalSchema: "eventing",
                        principalTable: "webhook_subscription",
                        principalColumns: new[] { "tenant", "subscription_id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference",
                sql: "notification_type BETWEEN 0 AND 8");

            migrationBuilder.CreateIndex(
                name: "IX_api_key_key_prefix",
                schema: "eventing",
                table: "api_key",
                column: "key_prefix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_api_key_user_id",
                schema: "eventing",
                table: "api_key",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_event_mod_pairs",
                schema: "eventing",
                table: "event",
                column: "mod_pairs")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_event_module_ids",
                schema: "eventing",
                table: "event",
                column: "module_ids")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_event_tenant_date_of_occurrence",
                schema: "eventing",
                table: "event",
                columns: new[] { "tenant", "date_of_occurrence" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_tenant_event_id",
                schema: "eventing",
                table: "webhook_delivery",
                columns: new[] { "tenant", "event_id" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_tenant_status_date_of_next_attempt",
                schema: "eventing",
                table: "webhook_delivery",
                columns: new[] { "tenant", "status", "date_of_next_attempt" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_tenant_subscription_id",
                schema: "eventing",
                table: "webhook_delivery",
                columns: new[] { "tenant", "subscription_id" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscription_tenant_enabled",
                schema: "eventing",
                table: "webhook_subscription",
                columns: new[] { "tenant", "enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscription_tenant_user_id",
                schema: "eventing",
                table: "webhook_subscription",
                columns: new[] { "tenant", "user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscription_user_id",
                schema: "eventing",
                table: "webhook_subscription",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "api_key",
                schema: "eventing");

            migrationBuilder.DropTable(
                name: "webhook_delivery",
                schema: "eventing");

            migrationBuilder.DropTable(
                name: "event",
                schema: "eventing");

            migrationBuilder.DropTable(
                name: "webhook_subscription",
                schema: "eventing");

            migrationBuilder.DropCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference");

            migrationBuilder.AddCheckConstraint(
                name: "CK_notification_preference_notification_type_Enum",
                schema: "user",
                table: "notification_preference",
                sql: "notification_type BETWEEN 0 AND 7");
        }
    }
}