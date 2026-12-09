using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>
/// The author's display name when the post was written: a snapshot of the token's "name" claim (the email in
/// the prototype), so the list can show who wrote a post without asking Identity. It is not updated later.
/// </summary>
public sealed record AuthorName
{
    // ASP.NET Core Identity's limit for user names and emails.
    public const int MaxLength = 256;

    private AuthorName(string value) => Value = value;

    public string Value { get; }

    public static Result<AuthorName> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
        {
            return new ValidationError($"Author name must be 1-{MaxLength} characters.");
        }

        // PostgreSQL text cannot store U+0000.
        return value.Contains('\0', StringComparison.Ordinal)
            ? new ValidationError("Author name must not contain NUL characters.")
            : new AuthorName(value);
    }
}
