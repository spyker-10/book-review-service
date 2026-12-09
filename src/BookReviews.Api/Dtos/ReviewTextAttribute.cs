using System.ComponentModel.DataAnnotations;
using BookReviews.Core.Reviews;

namespace BookReviews.Api.Dtos;

/// <summary>Applies the review text rules: required, bounded length, no control characters.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ReviewTextAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        ReviewRules.ValidateText(value as string) is { } error
            ? new ValidationResult(error, validationContext.MemberName is { } member ? [member] : null)
            : ValidationResult.Success;
}
