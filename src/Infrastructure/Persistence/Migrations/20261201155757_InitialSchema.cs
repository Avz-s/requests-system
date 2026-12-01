using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RequestsSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "und-x-icu"),
                    organization_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    priority = table.Column<short>(type: "smallint", nullable: false),
                    assigned_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_requests", x => x.id);
                    table.CheckConstraint("ck_requests_priority", "priority BETWEEN 1 AND 3");
                    table.CheckConstraint("ck_requests_status", "status BETWEEN 1 AND 4");
                    table.CheckConstraint("ck_requests_version", "version >= 1");
                });

            migrationBuilder.CreateTable(
                name: "request_status_history",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    request_id = table.Column<int>(type: "integer", nullable: false),
                    previous_status = table.Column<short>(type: "smallint", nullable: false),
                    new_status = table.Column<short>(type: "smallint", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    changed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_request_status_history", x => x.id);
                    table.CheckConstraint("ck_request_status_history_new_status", "new_status BETWEEN 1 AND 4");
                    table.CheckConstraint("ck_request_status_history_previous_status", "previous_status BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "fk_request_status_history_requests",
                        column: x => x.request_id,
                        principalTable: "requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_request_status_history_request_id_changed_at_id",
                table: "request_status_history",
                columns: new[] { "request_id", "changed_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_assigned_to_created_at_id",
                table: "requests",
                columns: new[] { "assigned_to", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_created_at_id",
                table: "requests",
                columns: new[] { "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_organization_name_created_at_id",
                table: "requests",
                columns: new[] { "organization_name", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_organization_name_trgm",
                table: "requests",
                column: "organization_name")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_priority_id",
                table: "requests",
                columns: new[] { "priority", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_status_created_at_id",
                table: "requests",
                columns: new[] { "status", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_title_id",
                table: "requests",
                columns: new[] { "title", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_title_trgm",
                table: "requests",
                column: "title")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_updated_at_id",
                table: "requests",
                columns: new[] { "updated_at", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "request_status_history");

            migrationBuilder.DropTable(
                name: "requests");
        }
    }
}
