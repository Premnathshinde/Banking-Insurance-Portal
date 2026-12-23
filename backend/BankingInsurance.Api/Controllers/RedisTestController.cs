using BankingInsurance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankingInsurance.Api.Controllers;

[ApiController]
[Route("api/redis-test")]
[Authorize]
public class RedisTestController : ControllerBase
{
    private readonly RedisTestService _service;

    public RedisTestController(RedisTestService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Test()
    {
        var result = await _service.TestRedisAsync();

        return Ok(new
        {
            success = true,
            message = result
        });
    }
}