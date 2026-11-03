using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace CommUnity.Api.Auth;

public sealed class SessionStore
{
    private readonly ConcurrentDictionary<string, Session> _sessions = new();

    public string Create(int userId, string email, string role)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _sessions[token] = new Session(userId, email, role, DateTimeOffset.UtcNow.AddHours(12));
        return token;
    }

    public bool TryGet(string token, out Session? session)
    {
        if (_sessions.TryGetValue(token, out session))
        {
            if (session.ExpiresAt > DateTimeOffset.UtcNow)
                return true;
            _sessions.TryRemove(token, out _);
        }
        session = null;
        return false;
    }

    public sealed record Session(int UserId, string Email, string Role, DateTimeOffset ExpiresAt);
}
