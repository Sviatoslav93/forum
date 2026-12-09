using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>The text of a post, 1–5000 characters, not only whitespace, with no NUL characters.</summary>
public sealed record PostContent
{
    public const int MaxLength = 5000;

    private PostContent(string value) => Value = value;

    public string Value { get; }

    public static Result<PostContent> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
        {
            return new ValidationError($"Post content must be 1-{MaxLength} characters.");
        }

        // PostgreSQL text and jsonb cannot store U+0000; without this check the insert fails with a 500.
        return value.Contains('\0', StringComparison.Ordinal)
            ? new ValidationError("Post content must not contain NUL characters.")
            : new PostContent(value);
    }
}
