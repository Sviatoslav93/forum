using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Forum.Discussions.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210103746_AddPostsAuthorIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(name: "IX_posts_author_id", table: "posts", column: "author_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_posts_author_id", table: "posts");
    }
}
