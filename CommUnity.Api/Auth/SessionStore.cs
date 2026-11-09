using System.Security.Cryptography;
using System.Text;
using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Auth;

public sealed class SessionStore(CommUnityDbContext database)
{
    public async Task<string> CreateAsync(int userId, string email, string role)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        database.Sessions.Add(new UserSessionRecord
        {
            TokenHash = Hash(token),
            UserId = userId,
            Email = email,
            Role = role
        });
        await database.SaveChangesAsync();
        return token;
    }

    public async Task<UserSessionRecord?> TryGetAsync(string token) =>
        await database.Sessions.AsNoTracking().FirstOrDefaultAsync(session => session.TokenHash == Hash(token));

    public async Task RevokeAsync(string token)
    {
        await database.Sessions.Where(session => session.TokenHash == Hash(token)).ExecuteDeleteAsync();
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
