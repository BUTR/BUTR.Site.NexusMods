using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserLinkProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                schema: "user",
                table: "user_linked_module",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Instant>(
                name: "date_of_creation",
                schema: "user",
                table: "user_linked_module",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                schema: "user",
                table: "user_linked_mod",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Instant>(
                name: "date_of_creation",
                schema: "user",
                table: "user_linked_mod",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "user",
                table: "user_linked_module");

            migrationBuilder.DropColumn(
                name: "date_of_creation",
                schema: "user",
                table: "user_linked_module");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "user",
                table: "user_linked_mod");

            migrationBuilder.DropColumn(
                name: "date_of_creation",
                schema: "user",
                table: "user_linked_mod");
        }
    }
}