using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Forum.Moderation.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209143827_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "blocked_users",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                blocked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_blocked_users", x => x.user_id);
            }
        );

        migrationBuilder.CreateTable(
            name: "inbox_messages",
            columns: table => new
            {
                message_id = table.Column<Guid>(type: "uuid", nullable: false),
                consumer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_inbox_messages", x => new { x.message_id, x.consumer });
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
            name: "post_snapshots",
            columns: table => new
            {
                post_id = table.Column<Guid>(type: "uuid", nullable: false),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_post_snapshots", x => x.post_id);
            }
        );

        migrationBuilder.CreateTable(
            name: "reported_users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                threshold_reached_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                version = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reported_users", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "reports",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                post_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                filed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reported_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason_category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reason_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reports", x => x.id);
                table.ForeignKey(
                    name: "FK_reports_reported_users_reported_user_id",
                    column: x => x.reported_user_id,
                    principalTable: "reported_users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_outbox_messages_occurred_at",
            table: "outbox_messages",
            column: "occurred_at",
            filter: "processed_at IS NULL"
        );

        migrationBuilder.CreateIndex(
            name: "IX_reports_reported_user_id_reporter_id",
            table: "reports",
            columns: new[] { "reported_user_id", "reporter_id" },
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "blocked_users");

        migrationBuilder.DropTable(name: "inbox_messages");

        migrationBuilder.DropTable(name: "outbox_messages");

        migrationBuilder.DropTable(name: "post_snapshots");

        migrationBuilder.DropTable(name: "reports");

        migrationBuilder.DropTable(name: "reported_users");
    }
}
