using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Domain;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Identity.Infrastructure.Sessions;

public interface IUserSessionStore
{
    Task<string> OpenAsync(Guid userId, ClientContext client, CancellationToken cancellationToken, TimeSpan? lifetime = null);

    Task<bool> IsActiveAsync(string token, CancellationToken cancellationToken);

    Task RevokeAsync(string token, CancellationToken cancellationToken);

    Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class UserSessionStore : IUserSessionStore
{
    public const string TokenClaim = "session_token";
    public static readonly TimeSpan StudentLifetime = TimeSpan.FromDays(30);
    public static readonly TimeSpan OwnerLifetime = TimeSpan.FromHours(12);

    private readonly IdentityDbContext _db;
    private readonly TimeProvider _time;

    public UserSessionStore(IdentityDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<string> OpenAsync(Guid userId, ClientContext client, CancellationToken cancellationToken, TimeSpan? lifetime = null)
    {
        var token = TokenHasher.CreateToken();
        var now = _time.GetUtcNow();
        var session = UserSession.Open(
            userId,
            TokenHasher.Hash(token),
            now,
            now.Add(lifetime ?? StudentLifetime),
            Trim(client.UserAgent, 256),
            Trim(client.IpAddress, 64));

        _db.UserSessions.Add(session);
        await _db.SaveChangesAsync(cancellationToken);
        return token;
    }

    public async Task<bool> IsActiveAsync(string token, CancellationToken cancellationToken)
    {
        var hash = TokenHasher.Hash(token);
        var session = await _db.UserSessions.SingleOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        return session is not null && session.IsActive(_time.GetUtcNow());
    }

    public async Task RevokeAsync(string token, CancellationToken cancellationToken)
    {
        var hash = TokenHasher.Hash(token);
        var session = await _db.UserSessions.SingleOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        if (session is null)
        {
            return;
        }

        session.Revoke(_time.GetUtcNow());
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var sessions = await _db.UserSessions
            .Where(item => item.UserId == userId && item.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(now);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
