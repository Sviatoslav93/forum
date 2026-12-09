using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Forum.Moderation.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209205418_AddReportAssessment : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "assessed_at",
            table: "reports",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "assessment_rationale",
            table: "reports",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "assessment_rule_id",
            table: "reports",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "assessment_rules_version",
            table: "reports",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true
        );

        migrationBuilder.AddColumn<bool>(
            name: "assessment_violates",
            table: "reports",
            type: "boolean",
            nullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "assessed_at", table: "reports");

        migrationBuilder.DropColumn(name: "assessment_rationale", table: "reports");

        migrationBuilder.DropColumn(name: "assessment_rule_id", table: "reports");

        migrationBuilder.DropColumn(name: "assessment_rules_version", table: "reports");

        migrationBuilder.DropColumn(name: "assessment_violates", table: "reports");
    }
}
