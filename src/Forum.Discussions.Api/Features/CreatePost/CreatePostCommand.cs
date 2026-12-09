using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Features.CreatePost;

/// <summary>Publish a new post. The author comes from the token, never from the request body.</summary>
public sealed record CreatePostCommand(UserId AuthorId, string? AuthorName, string? Content) : ICommand<PostId>;
