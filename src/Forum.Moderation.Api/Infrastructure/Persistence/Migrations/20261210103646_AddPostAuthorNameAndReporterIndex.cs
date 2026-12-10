using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Forum.Moderation.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210103646_AddPostAuthorNameAndReporterIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "author_name",
            table: "post_snapshots",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true
        );

        migrationBuilder.CreateIndex(name: "IX_reports_reporter_id", table: "reports", column: "reporter_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_reports_reporter_id", table: "reports");

        migrationBuilder.DropColumn(name: "author_name", table: "post_snapshots");
    }
}
