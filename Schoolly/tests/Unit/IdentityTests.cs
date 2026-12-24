using Schoolly.Identity.Infrastructure;

namespace Schoolly.UnitTests;

public class IdentityTests
{
    [Fact]
    public void Password_hash_verifies_correct_password_and_rejects_wrong()
    {
        var hash = PasswordHasher.Hash("StrongPass!123");

        Assert.True(PasswordHasher.Verify("StrongPass!123", hash));
        Assert.False(PasswordHasher.Verify("WrongPass!123", hash));
        Assert.False(PasswordHasher.Verify("StrongPass!123", "invalid-hash"));
    }

    [Fact]
    public void Jwt_access_token_has_three_segments()
    {
        var token = JwtTokenService.CreateAccessToken(
            signingKey: "dev-signing-key-at-least-32-bytes-long!!",
            issuer: "schoolly",
            audience: "schoolly-web",
            userId: Guid.NewGuid(),
            schoolId: Guid.NewGuid(),
            allCampuses: true,
            campusIds: [],
            permissions: ["students.profile.view:school"],
            lifetime: TimeSpan.FromMinutes(15));

        Assert.Equal(3, token.Split('.').Length);
    }

    [Fact]
    public void Refresh_token_hash_is_deterministic_and_hex()
    {
        var token = JwtTokenService.CreateRefreshToken();
        var hash1 = JwtTokenService.HashRefreshToken(token);
        var hash2 = JwtTokenService.HashRefreshToken(token);

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
    }
}
