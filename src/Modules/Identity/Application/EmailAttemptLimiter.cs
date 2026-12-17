using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Identity.Application;

public sealed class EmailAttemptLimiter
{
    private readonly IMemoryCache _cache;
    private readonly int _permitLimit;
    private readonly TimeSpan _window = TimeSpan.FromHours(1);

    public EmailAttemptLimiter(IMemoryCache cache, IOptions<AuthOptions> options)
    {
        _cache = cache;
        _permitLimit = Math.Max(1, options.Value.RecoveryPermitLimit);
    }

    public bool TryConsume(string purpose, string email)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));
        var key = $"{purpose}:{hash}";
        var counter = _cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _window;
            return new AttemptCounter();
        })!;

        if (counter.Value >= _permitLimit)
        {
            return false;
        }

        counter.Value++;
        return true;
    }

    private sealed class AttemptCounter
    {
        public int Value { get; set; }
    }
}
