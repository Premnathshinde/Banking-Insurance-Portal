using Microsoft.Extensions.Caching.Distributed;

namespace BankingInsurance.Api.Services;

public class RedisTestService
{
    private readonly IDistributedCache _cache;

    public RedisTestService(IDistributedCache cache)
    {
        _cache = cache;
    }

    public async Task<string> TestRedisAsync()
    {
        await _cache.SetStringAsync(
            "redis-test",
            "Banking Insurance Redis Connected"
        );

        return await _cache.GetStringAsync("redis-test")
               ?? "Redis value not found";
    }
}