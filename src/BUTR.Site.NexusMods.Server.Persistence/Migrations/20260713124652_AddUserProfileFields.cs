using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserProfileFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "email",
                schema: "user",
                table: "user",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Instant>(
                name: "email_confirmation_sent_at",
                schema: "user",
                table: "user",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "email_confirmation_token",
                schema: "user",
                table: "user",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "email_confirmed",
                schema: "user",
                table: "user",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "username",
                schema: "user",
                table: "user",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "email",
                schema: "user",
                table: "user");

            migrationBuilder.DropColumn(
                name: "email_confirmation_sent_at",
                schema: "user",
                table: "user");

            migrationBuilder.DropColumn(
                name: "email_confirmation_token",
                schema: "user",
                table: "user");

            migrationBuilder.DropColumn(
                name: "email_confirmed",
                schema: "user",
                table: "user");

            migrationBuilder.DropColumn(
                name: "username",
                schema: "user",
                table: "user");
        }
    }
}