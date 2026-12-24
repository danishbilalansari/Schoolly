namespace Schoolly.Identity.Contracts;

public sealed record LoginRequest(
    string Email,
    string Password,
    Guid? SchoolId = null);

public sealed record LoginResponse(
    string AccessToken,
    string RefreshToken,
    int ExpiresInSeconds,
    Guid UserId,
    Guid SchoolId,
    bool AllCampuses,
    IReadOnlyList<Guid> CampusIds);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record SwitchSchoolRequest(Guid SchoolId, string RefreshToken);
