using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;
using System.Text.Json;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "autocomplete");

            migrationBuilder.EnsureSchema(
                name: "crash_report");

            migrationBuilder.EnsureSchema(
                name: "statistics");

            migrationBuilder.EnsureSchema(
                name: "exception");

            migrationBuilder.EnsureSchema(
                name: "user");

            migrationBuilder.EnsureSchema(
                name: "mod");

            migrationBuilder.EnsureSchema(
                name: "module");

            migrationBuilder.EnsureSchema(
                name: "quartz");

            migrationBuilder.EnsureSchema(
                name: "tenant");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:natural", "und-u-kn-true,und-u-kn-true,icu,True");

            migrationBuilder.CreateSequence<int>(
                name: "quartz_log_id_seq",
                schema: "quartz");

            migrationBuilder.CreateTable(
                name: "mod_user",
                schema: "mod",
                columns: table => new
                {
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod_user", x => new { x.mod_provider_type, x.user_id });
                    table.CheckConstraint("CK_mod_user_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                });

            migrationBuilder.CreateTable(
                name: "quartz_log",
                schema: "quartz",
                columns: table => new
                {
                    run_instance_id = table.Column<string>(type: "text", nullable: false),
                    job_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    job_group = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    trigger_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    trigger_group = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    fire_time_utc = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    quartz_log_id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('\"quartz\".\"quartz_log_id_seq\"')"),
                    job_run_time = table.Column<Duration>(type: "interval", nullable: false),
                    schedule_fire_time_utc = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    is_success = table.Column<bool>(type: "boolean", nullable: true),
                    is_exception = table.Column<bool>(type: "boolean", nullable: true),
                    is_vetoed = table.Column<bool>(type: "boolean", nullable: true),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    result = table.Column<string>(type: "text", nullable: true),
                    return_code = table.Column<string>(type: "text", nullable: true),
                    date_added_utc = table.Column<Instant>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    machine_name = table.Column<string>(type: "text", nullable: true),
                    log_detail = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quartz_log", x => new { x.run_instance_id, x.job_name, x.job_group, x.trigger_name, x.trigger_group, x.fire_time_utc });
                });

            migrationBuilder.CreateTable(
                name: "tenant",
                schema: "tenant",
                columns: table => new
                {
                    id = table.Column<byte>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user",
                schema: "user",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "autocomplete",
                schema: "autocomplete",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: false, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_autocomplete", x => new { x.tenant, x.id });
                    table.ForeignKey(
                        name: "FK_autocomplete_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<byte>(type: "smallint", nullable: false),
                    game_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    exception = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report", x => new { x.tenant, x.id });
                    table.ForeignKey(
                        name: "FK_crash_report_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_per_day",
                schema: "statistics",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    date = table.Column<LocalDate>(type: "date", nullable: false),
                    game_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_per_day", x => new { x.tenant, x.date, x.game_version, x.mod_provider_type, x.mod_id, x.module_id, x.module_version });
                    table.CheckConstraint("CK_crash_report_per_day_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_crash_report_per_day_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_per_month",
                schema: "statistics",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    date = table.Column<LocalDate>(type: "date", nullable: false),
                    game_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_per_month", x => new { x.tenant, x.date, x.game_version, x.mod_provider_type, x.mod_id, x.module_id, x.module_version });
                    table.CheckConstraint("CK_crash_report_per_month_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_crash_report_per_month_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_search",
                schema: "crash_report",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    version = table.Column<byte>(type: "smallint", nullable: false),
                    game_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    first_exception_type_id = table.Column<string>(type: "text", nullable: false),
                    exception = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    module_ids = table.Column<string[]>(type: "text[]", nullable: false),
                    mod_pairs = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_search", x => new { x.tenant, x.id });
                    table.ForeignKey(
                        name: "FK_crash_report_search_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_to_file_ignored",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    file_id = table.Column<string>(type: "text", nullable: false, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_to_file_ignored", x => new { x.tenant, x.file_id });
                    table.ForeignKey(
                        name: "FK_crash_report_to_file_ignored_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_score_involved",
                schema: "statistics",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    game_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    involved_count = table.Column<int>(type: "integer", nullable: false),
                    not_involved_count = table.Column<int>(type: "integer", nullable: false),
                    total_count = table.Column<int>(type: "integer", nullable: false),
                    value = table.Column<int>(type: "integer", nullable: false),
                    crash_score = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_score_involved", x => new { x.tenant, x.id });
                    table.ForeignKey(
                        name: "FK_crash_score_involved_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exception_type",
                schema: "exception",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    exception_type_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exception_type", x => new { x.tenant, x.exception_type_id });
                    table.ForeignKey(
                        name: "FK_exception_type_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mod",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    name = table.Column<string>(type: "text", nullable: true, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod", x => new { x.tenant, x.mod_provider_type, x.mod_id });
                    table.CheckConstraint("CK_mod_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_mod_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mod_processed_file",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    mod_provider_file_id = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    module_count = table.Column<int>(type: "integer", nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    date_of_processing = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod_processed_file", x => new { x.tenant, x.mod_provider_type, x.mod_id, x.mod_provider_file_id });
                    table.CheckConstraint("CK_mod_processed_file_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_mod_processed_file_status_Enum", "status BETWEEN 0 AND 2");
                    table.ForeignKey(
                        name: "FK_mod_processed_file_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "module",
                schema: "module",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_module", x => new { x.tenant, x.module_id });
                    table.ForeignKey(
                        name: "FK_module_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "top_exceptions_type",
                schema: "statistics",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    exceptions_type_id = table.Column<string>(type: "text", nullable: false),
                    count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_top_exceptions_type", x => new { x.tenant, x.exceptions_type_id });
                    table.ForeignKey(
                        name: "FK_top_exceptions_type_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "integration",
                schema: "user",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    integration_type = table.Column<int>(type: "integer", nullable: false),
                    integration_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    configuration_enc = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    last_refreshed_at = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    last_used_at = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_integration", x => new { x.user_id, x.integration_type });
                    table.CheckConstraint("CK_integration_integration_type_Enum", "integration_type BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_integration_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_owned_tenant",
                schema: "user",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    integration_type = table.Column<int>(type: "integer", nullable: false),
                    tenant = table.Column<byte>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_owned_tenant", x => new { x.user_id, x.integration_type });
                    table.CheckConstraint("CK_user_owned_tenant_integration_type_Enum", "integration_type BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_user_owned_tenant_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_owned_tenant_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_role_per_tenant",
                schema: "user",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_role_per_tenant", x => new { x.tenant, x.user_id });
                    table.ForeignKey(
                        name: "FK_user_role_per_tenant_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_role_per_tenant_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_to_file",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    crash_report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_id = table.Column<string>(type: "text", nullable: false, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_to_file", x => new { x.tenant, x.crash_report_id, x.file_id });
                    table.ForeignKey(
                        name: "FK_crash_report_to_file_crash_report_tenant_crash_report_id",
                        columns: x => new { x.tenant, x.crash_report_id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_to_file_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_to_metadata",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    crash_report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_name = table.Column<string>(type: "text", nullable: true),
                    application_version = table.Column<string>(type: "text", nullable: true, collation: "natural"),
                    loader_name = table.Column<string>(type: "text", nullable: true),
                    loader_version = table.Column<string>(type: "text", nullable: true, collation: "natural"),
                    launcher_type = table.Column<string>(type: "text", nullable: true),
                    launcher_version = table.Column<string>(type: "text", nullable: true, collation: "natural"),
                    runtime = table.Column<string>(type: "text", nullable: true, collation: "natural"),
                    operating_system_type = table.Column<string>(type: "text", nullable: true),
                    operating_system_version = table.Column<string>(type: "text", nullable: true, collation: "natural"),
                    additional_data = table.Column<JsonDocument>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_to_metadata", x => new { x.tenant, x.crash_report_id });
                    table.ForeignKey(
                        name: "FK_crash_report_to_metadata_crash_report_tenant_crash_report_id",
                        columns: x => new { x.tenant, x.crash_report_id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_to_metadata_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_search_involved",
                schema: "crash_report",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    involved_index = table.Column<int>(type: "integer", nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_search_involved", x => new { x.tenant, x.id, x.involved_index });
                    table.ForeignKey(
                        name: "FK_crash_report_search_involved_crash_report_search_tenant_id",
                        columns: x => new { x.tenant, x.id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report_search",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_search_involved_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_crash_report_feedback",
                schema: "user",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    crash_report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    comment = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_crash_report_feedback", x => new { x.tenant, x.user_id, x.crash_report_id });
                    table.CheckConstraint("CK_user_crash_report_feedback_status_Enum", "status BETWEEN 1 AND 7");
                    table.ForeignKey(
                        name: "FK_user_crash_report_feedback_crash_report_search_tenant_crash~",
                        columns: x => new { x.tenant, x.crash_report_id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report_search",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_crash_report_feedback_crash_report_tenant_crash_report~",
                        columns: x => new { x.tenant, x.crash_report_id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_crash_report_feedback_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_crash_report_feedback_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mod_to_release",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    mod_provider_file_id = table.Column<string>(type: "text", nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    generic_manifest = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    full_manifest = table.Column<JsonDocument>(type: "jsonb", nullable: false)
                        .Annotation("Npgsql:Compression:", "lz4"),
                    date_of_upload = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod_to_release", x => new { x.tenant, x.mod_provider_type, x.mod_id, x.mod_provider_file_id, x.module_id, x.module_version });
                    table.CheckConstraint("CK_mod_to_release_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_mod_to_release_mod_tenant_mod_provider_type_mod_id",
                        columns: x => new { x.tenant, x.mod_provider_type, x.mod_id },
                        principalSchema: "mod",
                        principalTable: "mod",
                        principalColumns: new[] { "tenant", "mod_provider_type", "mod_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_to_release_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mod_user_linked_mod",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: false),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    link_type = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod_user_linked_mod", x => new { x.tenant, x.user_id, x.mod_provider_type, x.mod_id, x.link_type });
                    table.CheckConstraint("CK_mod_user_linked_mod_link_type_Enum", "link_type BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_mod_user_linked_mod_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_mod_user_linked_mod_mod_tenant_mod_provider_type_mod_id",
                        columns: x => new { x.tenant, x.mod_provider_type, x.mod_id },
                        principalSchema: "mod",
                        principalTable: "mod",
                        principalColumns: new[] { "tenant", "mod_provider_type", "mod_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_user_linked_mod_mod_user_mod_provider_type_user_id",
                        columns: x => new { x.mod_provider_type, x.user_id },
                        principalSchema: "mod",
                        principalTable: "mod_user",
                        principalColumns: new[] { "mod_provider_type", "user_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_user_linked_mod_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_linked_mod",
                schema: "user",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    link_type = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_linked_mod", x => new { x.tenant, x.user_id, x.mod_provider_type, x.mod_id, x.link_type });
                    table.CheckConstraint("CK_user_linked_mod_link_type_Enum", "link_type BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_user_linked_mod_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_user_linked_mod_mod_tenant_mod_provider_type_mod_id",
                        columns: x => new { x.tenant, x.mod_provider_type, x.mod_id },
                        principalSchema: "mod",
                        principalTable: "mod",
                        principalColumns: new[] { "tenant", "mod_provider_type", "mod_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_linked_mod_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_linked_mod_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_module_manifest",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    hash = table.Column<string>(type: "text", nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    generic_manifest = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    full_manifest = table.Column<JsonDocument>(type: "jsonb", nullable: false)
                        .Annotation("Npgsql:Compression:", "lz4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_module_manifest", x => new { x.tenant, x.hash });
                    table.ForeignKey(
                        name: "FK_crash_report_module_manifest_module_tenant_module_id",
                        columns: x => new { x.tenant, x.module_id },
                        principalSchema: "module",
                        principalTable: "module",
                        principalColumns: new[] { "tenant", "module_id" });
                    table.ForeignKey(
                        name: "FK_crash_report_module_manifest_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_to_exception_type",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    crash_report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_index = table.Column<int>(type: "integer", nullable: false),
                    exception_type_id = table.Column<string>(type: "text", nullable: false),
                    involved_module_id = table.Column<string>(type: "text", nullable: true, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_to_exception_type", x => new { x.tenant, x.crash_report_id, x.order_index });
                    table.ForeignKey(
                        name: "FK_crash_report_to_exception_type_crash_report_tenant_crash_re~",
                        columns: x => new { x.tenant, x.crash_report_id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_to_exception_type_exception_type_tenant_except~",
                        columns: x => new { x.tenant, x.exception_type_id },
                        principalSchema: "exception",
                        principalTable: "exception_type",
                        principalColumns: new[] { "tenant", "exception_type_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_to_exception_type_module_tenant_involved_modul~",
                        columns: x => new { x.tenant, x.involved_module_id },
                        principalSchema: "module",
                        principalTable: "module",
                        principalColumns: new[] { "tenant", "module_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_to_exception_type_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mod_linked_module",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: false),
                    mod_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    link_type = table.Column<int>(type: "integer", nullable: false),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod_linked_module", x => new { x.tenant, x.mod_provider_type, x.mod_id, x.module_id, x.link_type });
                    table.CheckConstraint("CK_mod_linked_module_link_type_Enum", "link_type IN (1, 2)");
                    table.CheckConstraint("CK_mod_linked_module_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_mod_linked_module_mod_tenant_mod_provider_type_mod_id",
                        columns: x => new { x.tenant, x.mod_provider_type, x.mod_id },
                        principalSchema: "mod",
                        principalTable: "mod",
                        principalColumns: new[] { "tenant", "mod_provider_type", "mod_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_linked_module_module_tenant_module_id",
                        columns: x => new { x.tenant, x.module_id },
                        principalSchema: "module",
                        principalTable: "module",
                        principalColumns: new[] { "tenant", "module_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_linked_module_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_linked_module",
                schema: "user",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    nuser_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    link_type = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_linked_module", x => new { x.tenant, x.nuser_id, x.module_id, x.link_type });
                    table.CheckConstraint("CK_user_linked_module_link_type_Enum", "link_type IN (1)");
                    table.ForeignKey(
                        name: "FK_user_linked_module_module_tenant_module_id",
                        columns: x => new { x.tenant, x.module_id },
                        principalSchema: "module",
                        principalTable: "module",
                        principalColumns: new[] { "tenant", "module_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_linked_module_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_linked_module_user_nuser_id",
                        column: x => x.nuser_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crash_report_to_module",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    crash_report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    mod_provider_type = table.Column<int>(type: "integer", nullable: true),
                    mod_id = table.Column<string>(type: "text", nullable: true, collation: "natural"),
                    order_index = table.Column<int>(type: "integer", nullable: false),
                    involved_index = table.Column<int>(type: "integer", nullable: true),
                    module_version = table.Column<string>(type: "text", nullable: false, collation: "natural"),
                    manifest_hash = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_to_module", x => new { x.tenant, x.crash_report_id, x.module_id });
                    table.CheckConstraint("CK_crash_report_to_module_mod_provider_type_Enum", "mod_provider_type BETWEEN 0 AND 3");
                    table.CheckConstraint("ck_mod_pair_nulls", "(mod_provider_type IS NULL) = (mod_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_crash_report_to_module_crash_report_module_manifest_tenant_~",
                        columns: x => new { x.tenant, x.manifest_hash },
                        principalSchema: "crash_report",
                        principalTable: "crash_report_module_manifest",
                        principalColumns: new[] { "tenant", "hash" });
                    table.ForeignKey(
                        name: "FK_crash_report_to_module_crash_report_tenant_crash_report_id",
                        columns: x => new { x.tenant, x.crash_report_id },
                        principalSchema: "crash_report",
                        principalTable: "crash_report",
                        principalColumns: new[] { "tenant", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_to_module_mod_tenant_mod_provider_type_mod_id",
                        columns: x => new { x.tenant, x.mod_provider_type, x.mod_id },
                        principalSchema: "mod",
                        principalTable: "mod",
                        principalColumns: new[] { "tenant", "mod_provider_type", "mod_id" });
                    table.ForeignKey(
                        name: "FK_crash_report_to_module_module_tenant_module_id",
                        columns: x => new { x.tenant, x.module_id },
                        principalSchema: "module",
                        principalTable: "module",
                        principalColumns: new[] { "tenant", "module_id" });
                    table.ForeignKey(
                        name: "FK_crash_report_to_module_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "tenant",
                table: "tenant",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (byte)1, "Mount & Blade II: Bannerlord" },
                    { (byte)4, "Valheim" },
                    { (byte)5, "Terraria" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_autocomplete_tenant_type",
                schema: "autocomplete",
                table: "autocomplete",
                columns: new[] { "tenant", "type" });

            migrationBuilder.CreateIndex(
                name: "IX_autocomplete_tenant_type_value",
                schema: "autocomplete",
                table: "autocomplete",
                columns: new[] { "tenant", "type", "value" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_tenant_id",
                schema: "crash_report",
                table: "crash_report",
                columns: new[] { "tenant", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_module_manifest_tenant_module_id_module_version",
                schema: "crash_report",
                table: "crash_report_module_manifest",
                columns: new[] { "tenant", "module_id", "module_version" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_mod_pairs",
                schema: "crash_report",
                table: "crash_report_search",
                column: "mod_pairs")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_module_ids",
                schema: "crash_report",
                table: "crash_report_search",
                column: "module_ids")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_id",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_involved_tenant_id_involved_index",
                schema: "crash_report",
                table: "crash_report_search_involved",
                columns: new[] { "tenant", "id", "involved_index" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_exception_type_tenant_crash_report_id_order~",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                columns: new[] { "tenant", "crash_report_id", "order_index" },
                filter: "order_index IS NOT NULL")
                .Annotation("Npgsql:IndexInclude", new[] { "exception_type_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_exception_type_tenant_exception_type_id",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                columns: new[] { "tenant", "exception_type_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_exception_type_tenant_involved_module_id",
                schema: "crash_report",
                table: "crash_report_to_exception_type",
                columns: new[] { "tenant", "involved_module_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_metadata_additional_data",
                schema: "crash_report",
                table: "crash_report_to_metadata",
                column: "additional_data")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_crash_report_id_involved_index",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "crash_report_id", "involved_index" },
                filter: "involved_index IS NOT NULL")
                .Annotation("Npgsql:IndexInclude", new[] { "module_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_crash_report_id_mod_provider_~",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "crash_report_id", "mod_provider_type", "mod_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_involved_index",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "involved_index" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_manifest_hash",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "manifest_hash" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_mod_provider_type_mod_id_cras~",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "mod_provider_type", "mod_id", "crash_report_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_module_id",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "module_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_module_tenant_module_id_crash_report_id",
                schema: "crash_report",
                table: "crash_report_to_module",
                columns: new[] { "tenant", "module_id", "crash_report_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_score_involved_tenant_game_version",
                schema: "statistics",
                table: "crash_score_involved",
                columns: new[] { "tenant", "game_version" })
                .Annotation("Npgsql:IndexInclude", new[] { "module_id", "module_version", "not_involved_count", "involved_count", "value", "crash_score", "total_count" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_score_involved_tenant_game_version_module_id_module_v~",
                schema: "statistics",
                table: "crash_score_involved",
                columns: new[] { "tenant", "game_version", "module_id", "module_version" })
                .Annotation("Npgsql:IndexInclude", new[] { "not_involved_count", "involved_count", "value", "crash_score", "total_count" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_score_involved_tenant_module_id_module_version",
                schema: "statistics",
                table: "crash_score_involved",
                columns: new[] { "tenant", "module_id", "module_version" })
                .Annotation("Npgsql:IndexInclude", new[] { "game_version", "not_involved_count", "involved_count", "value", "crash_score", "total_count" });

            migrationBuilder.CreateIndex(
                name: "IX_mod_linked_module_tenant_module_id",
                schema: "mod",
                table: "mod_linked_module",
                columns: new[] { "tenant", "module_id" });

            migrationBuilder.CreateIndex(
                name: "IX_mod_to_release_full_manifest",
                schema: "mod",
                table: "mod_to_release",
                column: "full_manifest")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_mod_user_linked_mod_mod_provider_type_user_id",
                schema: "mod",
                table: "mod_user_linked_mod",
                columns: new[] { "mod_provider_type", "user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_mod_user_linked_mod_tenant_mod_provider_type_mod_id",
                schema: "mod",
                table: "mod_user_linked_mod",
                columns: new[] { "tenant", "mod_provider_type", "mod_id" });

            migrationBuilder.CreateIndex(
                name: "IX_user_crash_report_feedback_tenant_crash_report_id_user_id",
                schema: "user",
                table: "user_crash_report_feedback",
                columns: new[] { "tenant", "crash_report_id", "user_id" },
                unique: true)
                .Annotation("Npgsql:IndexInclude", new[] { "status", "comment" });

            migrationBuilder.CreateIndex(
                name: "IX_user_crash_report_feedback_tenant_status",
                schema: "user",
                table: "user_crash_report_feedback",
                columns: new[] { "tenant", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_user_crash_report_feedback_user_id",
                schema: "user",
                table: "user_crash_report_feedback",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_linked_mod_tenant_link_type",
                schema: "user",
                table: "user_linked_mod",
                columns: new[] { "tenant", "link_type" });

            migrationBuilder.CreateIndex(
                name: "IX_user_linked_mod_tenant_mod_provider_type_mod_id",
                schema: "user",
                table: "user_linked_mod",
                columns: new[] { "tenant", "mod_provider_type", "mod_id" });

            migrationBuilder.CreateIndex(
                name: "IX_user_linked_mod_tenant_user_id_mod_provider_type_mod_id",
                schema: "user",
                table: "user_linked_mod",
                columns: new[] { "tenant", "user_id", "mod_provider_type", "mod_id" });

            migrationBuilder.CreateIndex(
                name: "IX_user_linked_mod_user_id",
                schema: "user",
                table: "user_linked_mod",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_linked_module_nuser_id",
                schema: "user",
                table: "user_linked_module",
                column: "nuser_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_linked_module_tenant_module_id",
                schema: "user",
                table: "user_linked_module",
                columns: new[] { "tenant", "module_id" });

            migrationBuilder.CreateIndex(
                name: "IX_user_owned_tenant_tenant",
                schema: "user",
                table: "user_owned_tenant",
                column: "tenant");

            migrationBuilder.CreateIndex(
                name: "IX_user_role_per_tenant_user_id",
                schema: "user",
                table: "user_role_per_tenant",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "autocomplete",
                schema: "autocomplete");

            migrationBuilder.DropTable(
                name: "crash_report_per_day",
                schema: "statistics");

            migrationBuilder.DropTable(
                name: "crash_report_per_month",
                schema: "statistics");

            migrationBuilder.DropTable(
                name: "crash_report_search_involved",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_report_to_exception_type",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_report_to_file",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_report_to_file_ignored",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_report_to_metadata",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_report_to_module",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_score_involved",
                schema: "statistics");

            migrationBuilder.DropTable(
                name: "integration",
                schema: "user");

            migrationBuilder.DropTable(
                name: "mod_linked_module",
                schema: "mod");

            migrationBuilder.DropTable(
                name: "mod_processed_file",
                schema: "mod");

            migrationBuilder.DropTable(
                name: "mod_to_release",
                schema: "mod");

            migrationBuilder.DropTable(
                name: "mod_user_linked_mod",
                schema: "mod");

            migrationBuilder.DropTable(
                name: "quartz_log",
                schema: "quartz");

            migrationBuilder.DropTable(
                name: "top_exceptions_type",
                schema: "statistics");

            migrationBuilder.DropTable(
                name: "user_crash_report_feedback",
                schema: "user");

            migrationBuilder.DropTable(
                name: "user_linked_mod",
                schema: "user");

            migrationBuilder.DropTable(
                name: "user_linked_module",
                schema: "user");

            migrationBuilder.DropTable(
                name: "user_owned_tenant",
                schema: "user");

            migrationBuilder.DropTable(
                name: "user_role_per_tenant",
                schema: "user");

            migrationBuilder.DropTable(
                name: "exception_type",
                schema: "exception");

            migrationBuilder.DropTable(
                name: "crash_report_module_manifest",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "mod_user",
                schema: "mod");

            migrationBuilder.DropTable(
                name: "crash_report_search",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "crash_report",
                schema: "crash_report");

            migrationBuilder.DropTable(
                name: "mod",
                schema: "mod");

            migrationBuilder.DropTable(
                name: "user",
                schema: "user");

            migrationBuilder.DropTable(
                name: "module",
                schema: "module");

            migrationBuilder.DropTable(
                name: "tenant",
                schema: "tenant");

            migrationBuilder.DropSequence(
                name: "quartz_log_id_seq",
                schema: "quartz");
        }
    }
}