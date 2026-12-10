using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>Why the reporter submits the report: a category, and text of 1-500 characters. Required.</summary>
public sealed record Reason
{
    public const int MaxTextLength = 500;

    private Reason(ReasonCategory category, string text)
    {
        Category = category;
        Text = text;
    }

    public ReasonCategory Category { get; }

    public string Text { get; }

    public static Result<Reason> Create(string? category, string? text)
    {
        List<Error> errors = [];

        // Names only: Enum.TryParse would also take "2", or "Spam, Other" for a flags combination.
        var parsedCategory = Enum.GetValues<ReasonCategory>()
            .Select(value => (ReasonCategory?)value)
            .FirstOrDefault(value => string.Equals(value.ToString(), category, StringComparison.OrdinalIgnoreCase));
        if (parsedCategory is null)
        {
            errors.Add(
                new ValidationError($"Category must be one of: {string.Join(", ", Enum.GetNames<ReasonCategory>())}.")
            );
        }

        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength)
        {
            errors.Add(new ValidationError($"Reason text must be 1-{MaxTextLength} characters."));
        }
        else if (text.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add(new ValidationError("Reason text must not contain NUL characters."));
        }

        return errors.Count > 0 ? Result.Failure<Reason>([.. errors]) : new Reason(parsedCategory!.Value, text!);
    }
}
