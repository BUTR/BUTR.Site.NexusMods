using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPrimitiveMaxLengths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "role",
                schema: "user",
                table: "user_role_per_tenant",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "user",
                table: "user_linked_module",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "user",
                table: "user_linked_mod",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "exceptions_type_id",
                schema: "statistics",
                table: "top_exceptions_type",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "module",
                table: "module",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_user_linked_mod",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "user_id",
                schema: "mod",
                table: "mod_user_linked_mod",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "user_id",
                schema: "mod",
                table: "mod_user",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "mod",
                table: "mod_to_release",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "mod",
                table: "mod_to_release",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_provider_file_id",
                schema: "mod",
                table: "mod_to_release",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_to_release",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_provider_file_id",
                schema: "mod",
                table: "mod_processed_file",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_processed_file",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "mod",
                table: "mod_linked_module",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_linked_module",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "integration_id",
                schema: "user",
                table: "integration",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "exception_type_id",
                schema: "exception",
                table: "exception_type",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "statistics",
                table: "crash_score_involved",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "statistics",
                table: "crash_score_involved",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "statistics",
                table: "crash_score_involved",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "manifest_hash",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "file_id",
                schema: "crash_report",
                table: "crash_report_to_file_ignored",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "file_id",
                schema: "crash_report",
                table: "crash_report_to_file",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "involved_module_id",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "exception_type_id",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "crash_report",
                table: "crash_report_search_involved",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "url",
                schema: "crash_report",
                table: "crash_report_search",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "crash_report",
                table: "crash_report_search",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "first_exception_type_id",
                schema: "crash_report",
                table: "crash_report_search",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "hash",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "url",
                schema: "crash_report",
                table: "crash_report",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "crash_report",
                table: "crash_report",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "natural");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "role",
                schema: "user",
                table: "user_role_per_tenant",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "user",
                table: "user_linked_module",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "user",
                table: "user_linked_mod",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "exceptions_type_id",
                schema: "statistics",
                table: "top_exceptions_type",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512);

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "module",
                table: "module",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_user_linked_mod",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "user_id",
                schema: "mod",
                table: "mod_user_linked_mod",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256);

            migrationBuilder.AlterColumn<string>(
                name: "user_id",
                schema: "mod",
                table: "mod_user",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256);

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "mod",
                table: "mod_to_release",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "mod",
                table: "mod_to_release",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_provider_file_id",
                schema: "mod",
                table: "mod_to_release",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_to_release",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_provider_file_id",
                schema: "mod",
                table: "mod_processed_file",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_processed_file",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "mod",
                table: "mod_linked_module",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod_linked_module",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "mod",
                table: "mod",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "integration_id",
                schema: "user",
                table: "integration",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "exception_type_id",
                schema: "exception",
                table: "exception_type",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512);

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "statistics",
                table: "crash_score_involved",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "statistics",
                table: "crash_score_involved",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "statistics",
                table: "crash_score_involved",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "text",
                nullable: true,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "manifest_hash",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128);

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "crash_report",
                table: "crash_report_to_module",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "file_id",
                schema: "crash_report",
                table: "crash_report_to_file_ignored",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "file_id",
                schema: "crash_report",
                table: "crash_report_to_file",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "involved_module_id",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                type: "text",
                nullable: true,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "exception_type_id",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512);

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "crash_report",
                table: "crash_report_search_involved",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "url",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(2048)",
                oldMaxLength: 2048,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "first_exception_type_id",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512);

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "statistics",
                table: "crash_report_per_month",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "mod_id",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "statistics",
                table: "crash_report_per_day",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_version",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "module_id",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "hash",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128);

            migrationBuilder.AlterColumn<string>(
                name: "url",
                schema: "crash_report",
                table: "crash_report",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(2048)",
                oldMaxLength: 2048,
                oldCollation: "natural");

            migrationBuilder.AlterColumn<string>(
                name: "game_version",
                schema: "crash_report",
                table: "crash_report",
                type: "text",
                nullable: false,
                collation: "natural",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldCollation: "natural");
        }
    }
}