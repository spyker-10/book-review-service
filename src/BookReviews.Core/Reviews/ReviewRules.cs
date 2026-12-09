using System.Globalization;

namespace BookReviews.Core.Reviews;

public static class ReviewRules
{
    public const int MinScore = 1;
    public const int MaxScore = 10;
    public const int MaxTextLength = 2000;
    public const int MaxBookIdLength = 64;

    public static bool IsValidScore(int score) => score is >= MinScore and <= MaxScore;

    /// <returns>The reason the text is not acceptable, or <c>null</c> when it is valid.</returns>
    public static string? ValidateText(string? text)
    {
        var trimmed = text?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return "The review text is required.";
        }

        if (trimmed.Length > MaxTextLength)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"The review text must be at most {MaxTextLength} characters long.");
        }

        if (trimmed.Any(IsForbiddenCharacter))
        {
            return "The review text contains control characters that are not allowed.";
        }

        return null;
    }

    /// <summary>Trims the text and checks both values, for callers that must not store invalid data.</summary>
    public static string NormalizeText(string text, int score)
    {
        if (ValidateText(text) is { } error)
        {
            throw new ArgumentException(error, nameof(text));
        }

        if (!IsValidScore(score))
        {
            throw new ArgumentOutOfRangeException(nameof(score), score, "The score is out of range.");
        }

        return text.Trim();
    }

    private static bool IsForbiddenCharacter(char character) =>
        char.IsControl(character) && character is not ('\n' or '\r' or '\t');
}
