using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Forum.Discussions.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209110303_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "blocked_authors",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                blocked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_blocked_authors", x => x.user_id);
            }
        );

        migrationBuilder.CreateTable(
            name: "outbox_messages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                payload = table.Column<string>(type: "jsonb", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_messages", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "posts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                author_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                content = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_posts", x => x.id);
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_outbox_messages_occurred_at",
            table: "outbox_messages",
            column: "occurred_at",
            filter: "processed_at IS NULL"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "blocked_authors");

        migrationBuilder.DropTable(name: "outbox_messages");

        migrationBuilder.DropTable(name: "posts");
    }
}
