using System.Security.Cryptography;
using System.Text;
using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Auth;

public sealed class SessionStore(CommUnityDbContext database)
{
    private static readonly TimeSpan DefaultSessionLifetime = TimeSpan.FromDays(14);

    public async Task<string> CreateAsync(int userId, string email, string role, TimeSpan? lifetime = null)
    {
        var now = DateTime.UtcNow;
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        database.Sessions.Add(new UserSessionRecord
        {
            TokenHash = Hash(token),
            UserId = userId,
            Email = email,
            Role = role,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(lifetime ?? DefaultSessionLifetime)
        });

        await database.SaveChangesAsync();
        return token;
    }

    public async Task<UserSessionRecord?> TryGetAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var now = DateTime.UtcNow;
        var hash = Hash(token);

        return await database.Sessions
            .AsNoTracking()
            .FirstOrDefaultAsync(session =>
                session.TokenHash == hash &&
                session.ExpiresAtUtc > now);
    }

    public async Task RevokeAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        var hash = Hash(token);
        await database.Sessions
            .Where(session => session.TokenHash == hash)
            .ExecuteDeleteAsync();
    }

    public async Task RevokeAllForUserAsync(int userId)
    {
        if (userId <= 0)
            return;

        await database.Sessions
            .Where(session => session.UserId == userId)
            .ExecuteDeleteAsync();
    }

    public async Task<int> PurgeExpiredAsync()
    {
        var now = DateTime.UtcNow;
        return await database.Sessions
            .Where(session => session.ExpiresAtUtc <= now)
            .ExecuteDeleteAsync();
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}