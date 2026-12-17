using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Infrastructure.Auth;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Tests;

public class AuthProtectionTests
{
    [Theory]
    [InlineData(null, "/app")]
    [InlineData("", "/app")]
    [InlineData("/app/concursos", "/app/concursos")]
    [InlineData("//evil.example", "/app")]
    [InlineData("https://evil.example", "/app")]
    [InlineData("/\\evil.example", "/app")]
    public void Return_url_accepts_only_relative_paths(string? value, string expected)
    {
        Assert.Equal(expected, ReturnUrl.Normalize(value));
    }

    [Fact]
    public void Recovery_limiter_stops_after_the_configured_attempts()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var limiter = new EmailAttemptLimiter(cache, Options.Create(new AuthOptions { RecoveryPermitLimit = 2 }));

        Assert.True(limiter.TryConsume("reset", "pessoa@editalize.test"));
        Assert.True(limiter.TryConsume("reset", "pessoa@editalize.test"));
        Assert.False(limiter.TryConsume("reset", "PESSOA@editalize.test"));
        Assert.True(limiter.TryConsume("reset", "outra@editalize.test"));
    }
}
