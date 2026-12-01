using System;
using System.Collections.Generic;

using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EsignatureDemo.Migrations;

/// <inheritdoc />
public partial class _20261130231442_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "accounts",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                name = table.Column<string>(type: "text", nullable: false),
                email = table.Column<string>(type: "text", nullable: false),
                password_hash = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_accounts", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "data_protection_keys",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                friendly_name = table.Column<string>(type: "text", nullable: true),
                xml = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_data_protection_keys", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "templates",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                account_id = table.Column<int>(type: "integer", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                docuseal_id = table.Column<int>(type: "integer", nullable: false),
                slug = table.Column<string>(type: "text", nullable: false),
                external_id = table.Column<string>(type: "text", nullable: false),
                reusable = table.Column<bool>(type: "boolean", nullable: false),
                roles = table.Column<List<string>>(type: "text[]", nullable: false),
                archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_templates", x => x.id);
                table.ForeignKey(
                    name: "fk_templates_accounts_account_id",
                    column: x => x.account_id,
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "events",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                account_id = table.Column<int>(type: "integer", nullable: false),
                template_id = table.Column<int>(type: "integer", nullable: true),
                slug = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                kind = table.Column<string>(type: "text", nullable: false),
                starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_events", x => x.id);
                table.ForeignKey(
                    name: "fk_events_accounts_account_id",
                    column: x => x.account_id,
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_events_templates_template_id",
                    column: x => x.template_id,
                    principalTable: "templates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "submissions",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                account_id = table.Column<int>(type: "integer", nullable: false),
                template_id = table.Column<int>(type: "integer", nullable: false),
                docuseal_id = table.Column<int>(type: "integer", nullable: false),
                completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                expired_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_submissions", x => x.id);
                table.ForeignKey(
                    name: "fk_submissions_accounts_account_id",
                    column: x => x.account_id,
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_submissions_templates_template_id",
                    column: x => x.template_id,
                    principalTable: "templates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "submitters",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                submission_id = table.Column<int>(type: "integer", nullable: false),
                docuseal_id = table.Column<int>(type: "integer", nullable: false),
                slug = table.Column<string>(type: "text", nullable: false),
                external_id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                email = table.Column<string>(type: "text", nullable: true),
                role = table.Column<string>(type: "text", nullable: true),
                opened_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                declined_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_submitters", x => x.id);
                table.ForeignKey(
                    name: "fk_submitters_submissions_submission_id",
                    column: x => x.submission_id,
                    principalTable: "submissions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "attendees",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                account_id = table.Column<int>(type: "integer", nullable: false),
                event_id = table.Column<int>(type: "integer", nullable: false),
                submitter_id = table.Column<int>(type: "integer", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                email = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_attendees", x => x.id);
                table.ForeignKey(
                    name: "fk_attendees_accounts_account_id",
                    column: x => x.account_id,
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_attendees_events_event_id",
                    column: x => x.event_id,
                    principalTable: "events",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_attendees_submitters_submitter_id",
                    column: x => x.submitter_id,
                    principalTable: "submitters",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "documents",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                account_id = table.Column<int>(type: "integer", nullable: false),
                template_id = table.Column<int>(type: "integer", nullable: false),
                submission_id = table.Column<int>(type: "integer", nullable: true),
                attendee_id = table.Column<int>(type: "integer", nullable: true),
                archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_documents", x => x.id);
                table.ForeignKey(
                    name: "fk_documents_accounts_account_id",
                    column: x => x.account_id,
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_documents_attendees_attendee_id",
                    column: x => x.attendee_id,
                    principalTable: "attendees",
                    principalColumn: "id");
                table.ForeignKey(
                    name: "fk_documents_submissions_submission_id",
                    column: x => x.submission_id,
                    principalTable: "submissions",
                    principalColumn: "id");
                table.ForeignKey(
                    name: "fk_documents_templates_template_id",
                    column: x => x.template_id,
                    principalTable: "templates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_accounts_email",
            table: "accounts",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_attendees_account_id",
            table: "attendees",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_attendees_event_id_email",
            table: "attendees",
            columns: new[] { "event_id", "email" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_attendees_submitter_id",
            table: "attendees",
            column: "submitter_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_documents_account_id",
            table: "documents",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_documents_attendee_id",
            table: "documents",
            column: "attendee_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_documents_submission_id",
            table: "documents",
            column: "submission_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_documents_template_id",
            table: "documents",
            column: "template_id");

        migrationBuilder.CreateIndex(
            name: "ix_events_account_id",
            table: "events",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_events_slug",
            table: "events",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_events_template_id",
            table: "events",
            column: "template_id");

        migrationBuilder.CreateIndex(
            name: "ix_submissions_account_id",
            table: "submissions",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_submissions_docuseal_id",
            table: "submissions",
            column: "docuseal_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_submissions_template_id",
            table: "submissions",
            column: "template_id");

        migrationBuilder.CreateIndex(
            name: "ix_submitters_docuseal_id",
            table: "submitters",
            column: "docuseal_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_submitters_external_id",
            table: "submitters",
            column: "external_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_submitters_slug",
            table: "submitters",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_submitters_submission_id",
            table: "submitters",
            column: "submission_id");

        migrationBuilder.CreateIndex(
            name: "ix_templates_account_id",
            table: "templates",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_templates_docuseal_id",
            table: "templates",
            column: "docuseal_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_templates_external_id",
            table: "templates",
            column: "external_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_templates_slug",
            table: "templates",
            column: "slug",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "data_protection_keys");

        migrationBuilder.DropTable(
            name: "documents");

        migrationBuilder.DropTable(
            name: "attendees");

        migrationBuilder.DropTable(
            name: "events");

        migrationBuilder.DropTable(
            name: "submitters");

        migrationBuilder.DropTable(
            name: "submissions");

        migrationBuilder.DropTable(
            name: "templates");

        migrationBuilder.DropTable(
            name: "accounts");
    }
}