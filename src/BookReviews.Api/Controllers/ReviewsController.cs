using BookReviews.Api.Dtos;
using BookReviews.Api.RateLimiting;
using BookReviews.Core.Reviews;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookReviews.Api.Controllers;

[ApiController]
[Route("review")]
public sealed class ReviewsController(ReviewService reviewService) : ControllerBase
{
    /// <summary>Submits a review. It is accepted as pending and enriched with the book data asynchronously.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitingSetup.ReviewsPolicy)]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ReviewResponse>> Create(
        CreateReviewRequest request,
        CancellationToken cancellationToken)
    {
        var review = await reviewService.CreateAsync(request.Id!, request.Review!, request.Score, cancellationToken);

        if (review is null)
        {
            ModelState.AddModelError("id", "No book with this id exists in the catalog.");

            return ValidationProblem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                modelStateDictionary: ModelState);
        }

        return AcceptedAtAction(nameof(Get), new { id = review.Id }, ReviewResponse.From(review));
    }

    /// <summary>Returns a review: 202 while it is still pending, 200 once it has been processed.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var review = await reviewService.GetAsync(id, cancellationToken);

        if (review is null)
        {
            return NotFound();
        }

        var response = ReviewResponse.From(review);

        return review.Status == ReviewStatus.Pending ? Accepted(response) : Ok(response);
    }

    /// <summary>Updates the text and the score of a review.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewResponse>> Update(
        Guid id,
        UpdateReviewRequest request,
        CancellationToken cancellationToken)
    {
        var review = await reviewService.UpdateAsync(id, request.Review!, request.Score, cancellationToken);

        return review is null ? NotFound() : Ok(ReviewResponse.From(review));
    }

    /// <summary>Deletes a review.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await reviewService.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();
}
