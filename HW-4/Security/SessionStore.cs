using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace AuthDemo.Security;

public sealed class SessionStore(IMemoryCache cache)
{
    private readonly object refreshLock = new();

    public string CreateCookieSession(DateTimeOffset expires)
    {
        var id = Guid.NewGuid().ToString("N");
        cache.Set(("cookie", id), true, expires);
        return id;
    }

    public bool IsCookieSessionActive(string? id) =>
        id is not null && cache.TryGetValue(("cookie", id), out _);

    public void RevokeCookieSession(string? id)
    {
        if (id is not null)
            cache.Remove(("cookie", id));
    }

    public string CreateRefreshToken(string username)
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        cache.Set(("refresh", Hash(token)), username, TimeSpan.FromDays(7));
        return token;
    }

    public string? RedeemRefreshToken(string? token)
    {
        if (token is not { Length: 43 })
            return null;

        var key = ("refresh", Hash(token));
        lock (refreshLock)
        {
            if (!cache.TryGetValue<string>(key, out var username))
                return null;

            cache.Remove(key);
            return username;
        }
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
