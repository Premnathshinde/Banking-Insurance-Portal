
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BankingInsurance.Api;

namespace BankingInsurance.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly DashboardRepository _repository;
    private readonly ILogger<DashboardController> _logger;

    public DashboardController(
        DashboardRepository repository,
        ILogger<DashboardController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    // GET: api/dashboard/summary
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        CancellationToken cancellationToken)
    {
        try
        {
            string? userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            string? bankId =
                User.FindFirst("BankId")?.Value;

            string? role =
                User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    message = "Authenticated user information is missing."
                });
            }

            // Separate cache entries by user, bank and role.
            string cacheScope =
                $"{userId}|{bankId ?? "NoBank"}|{role ?? "NoRole"}";

            var response = await _repository.GetSummaryAsync(
                cacheScope, cancellationToken);

            Response.Headers["X-Cache"] =
                response.CacheHit ? "HIT" : "MISS";

            return Ok(response);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex, "Unable to load dashboard summary.");

            return Problem(
                title: "Unable to load dashboard summary.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // GET: api/dashboard/health
    [HttpGet("health")]
    public async Task<IActionResult> GetHealth(
        CancellationToken cancellationToken)
    {
        bool databaseHealthy =
            await _repository.CheckDatabaseHealthAsync(
                cancellationToken);

        bool redisHealthy =
            await _repository.CheckRedisHealthAsync(
                cancellationToken);

        return Ok(new
        {
            apiHealthy = true,
            databaseHealthy,
            redisHealthy
        });
    }

    // GET: api/dashboard/cache-health
    [HttpGet("cache-health")]
    public async Task<IActionResult> GetCacheHealth(
        CancellationToken cancellationToken)
    {
        bool redisHealthy =
            await _repository.CheckRedisHealthAsync(
                cancellationToken);

        return StatusCode(
            redisHealthy
                ? StatusCodes.Status200OK
                : StatusCodes.Status503ServiceUnavailable,
            new
            {
                redisHealthy,
                message = redisHealthy
                    ? "Redis connection successful."
                    : "Redis is unavailable."
            });
    }
}
