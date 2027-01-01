using Cinema.Api.DTOs;
using Cinema.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Cinema.Api.Controllers;

[ApiController]
[Route("api/movies")]
public sealed class MovieController(MovieService movieService) : ControllerBase
{
    private readonly MovieService _movieService = movieService;

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [HttpGet]
    public async Task<ActionResult<PagedResponse<MovieSummaryResponse>>> GetMovies(
        [FromQuery] MoviesRequest request,
        CancellationToken ct = default)
    {
        var movies = await _movieService.GetMovies(request.Limit, request.Cursor, request.Search, ct);

        return Ok(movies);
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [HttpGet("{movieId}")]
    public async Task<ActionResult<MovieDetailsResponse>> GetMovie(Guid movieId, CancellationToken ct = default)
    {
        var movie = await _movieService.GetMovie(movieId, ct);

        return movie is not null ? Ok(movie) : NotFound();
    }
}
