using BookReviews.Core.Reviews;

namespace BookReviews.UnitTests.Reviews;

public sealed class ReviewRulesTests
{

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Scores_outside_the_range_are_invalid(int score) => Assert.False(ReviewRules.IsValidScore(score));

    [Theory]
    [InlineData("Great book")]
    [InlineData("Line one\nLine two\r\n\tindented")]
    public void Ordinary_text_is_valid(string text) => Assert.Null(ReviewRules.ValidateText(text));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Missing_or_blank_text_is_invalid(string? text) => Assert.NotNull(ReviewRules.ValidateText(text));

    [Theory]
    [InlineData("null\0byte")]
    [InlineData("bell\u0007")]
    public void Text_with_control_characters_is_invalid(string text) => Assert.NotNull(ReviewRules.ValidateText(text));
}
