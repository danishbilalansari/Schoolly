using System.Security.Cryptography;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// RFC 6238 TOTP (6-digit, 30s window) for MFA and sensitive-action step-up verification.
/// </summary>
public static class TotpMfaService
{
    public static byte[] GenerateSecret(int length = 20) => RandomNumberGenerator.GetBytes(length);

    public static string GenerateCode(byte[] secret, DateTimeOffset? utcNow = null)
    {
        var counter = (utcNow ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / 30;
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);

        using var hmac = new HMACSHA1(secret);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary =
            ((hash[offset] & 0x7F) << 24) |
            ((hash[offset + 1] & 0xFF) << 16) |
            ((hash[offset + 2] & 0xFF) << 8) |
            (hash[offset + 3] & 0xFF);

        return (binary % 1_000_000).ToString("D6");
    }

    public static bool VerifyCode(byte[] secret, string code, DateTimeOffset? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 6) return false;
        var now = utcNow ?? DateTimeOffset.UtcNow;

        foreach (var drift in new[] { -30, 0, 30 })
        {
            var expected = GenerateCode(secret, now.AddSeconds(drift));
            if (CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(expected),
                System.Text.Encoding.ASCII.GetBytes(code)))
            {
                return true;
            }
        }

        return false;
    }
}
