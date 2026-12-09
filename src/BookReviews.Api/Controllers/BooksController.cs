using System.ComponentModel.DataAnnotations;
using BookReviews.Api.Dtos;
using BookReviews.Api.RateLimiting;
using BookReviews.Core.Books;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookReviews.Api.Controllers;

[ApiController]
[Route("book")]
public sealed class BooksController(IBookCatalog bookCatalog) : ControllerBase
{
    /// <summary>Searches the external catalog and returns one page of matching books.</summary>
    /// <param name="query">The keywords to look for.</param>
    /// <param name="page">The page of results, starting from 1. Each page has up to 32 books.</param>
    [HttpGet("search")]
    [EnableRateLimiting(RateLimitingSetup.SearchPolicy)]
    [ProducesResponseType<BookSearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BookSearchResponse>> Search(
        [FromQuery(Name = "q"), Required, StringLength(200)] string query,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await bookCatalog.SearchAsync(query.Trim(), page, cancellationToken);

        return Ok(BookSearchResponse.From(result, page));
    }
}
