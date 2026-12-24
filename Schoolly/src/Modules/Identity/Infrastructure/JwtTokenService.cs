using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// Issues short-lived HS256 JWT access tokens containing tenant, branch, and permission claims.
/// Signing key must come from configuration/vault, never hardcoded.
/// </summary>
public static class JwtTokenService
{
    public static string CreateAccessToken(
        string signingKey,
        string issuer,
        string audience,
        Guid userId,
        Guid schoolId,
        bool allCampuses,
        IReadOnlyList<Guid> campusIds,
        IReadOnlyList<string> permissions,
        TimeSpan lifetime)
    {
        var now = DateTimeOffset.UtcNow;
        var headerJson = """{"alg":"HS256","typ":"JWT"}""";

        var payload = new Dictionary<string, object?>
        {
            ["iss"] = issuer,
            ["aud"] = audience,
            ["sub"] = userId.ToString(),
            ["school_id"] = schoolId.ToString(),
            ["all_campuses"] = allCampuses,
            ["campus_id"] = campusIds.Select(id => id.ToString()).ToArray(),
            ["perm"] = permissions.ToArray(),
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.Add(lifetime).ToUnixTimeSeconds(),
        };

        var header = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var body = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var unsigned = $"{header}.{body}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(signingKey));
        var signature = Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(unsigned)));

        return $"{unsigned}.{signature}";
    }

    public static string CreateRefreshToken() =>
        Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string HashRefreshToken(string refreshToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
        return Convert.ToHexStringLower(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
