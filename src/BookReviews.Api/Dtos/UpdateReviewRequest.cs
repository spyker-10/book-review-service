using System.ComponentModel.DataAnnotations;
using BookReviews.Core.Reviews;

namespace BookReviews.Api.Dtos;

public sealed class UpdateReviewRequest
{
    /// <summary>Review text, up to 2000 characters.</summary>
    [ReviewText]
    public string? Review { get; init; }

    /// <summary>Score from 1 to 10.</summary>
    [Range(ReviewRules.MinScore, ReviewRules.MaxScore, ErrorMessage = "The score must be between {1} and {2}.")]
    public int Score { get; init; }
}
