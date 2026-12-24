using System.Collections.Concurrent;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// Per-key sign-in lockout / rate limiter (locks out after MaxFailedAttempts within LockoutWindow).
/// </summary>
public sealed class LoginRateLimiter(int maxFailedAttempts = 5, TimeSpan? lockoutWindow = null)
{
    private readonly TimeSpan _lockoutWindow = lockoutWindow ?? TimeSpan.FromMinutes(15);
    private readonly ConcurrentDictionary<string, AttemptState> _attempts = new(StringComparer.OrdinalIgnoreCase);

    public bool IsLockedOut(string key, DateTimeOffset? utcNow = null)
    {
        if (!_attempts.TryGetValue(key, out var state)) return false;
        var now = utcNow ?? DateTimeOffset.UtcNow;
        if (state.LockedUntil.HasValue && state.LockedUntil.Value > now) return true;
        return false;
    }

    public void RecordFailure(string key, DateTimeOffset? utcNow = null)
    {
        var now = utcNow ?? DateTimeOffset.UtcNow;
        _attempts.AddOrUpdate(
            key,
            _ => new AttemptState(1, maxFailedAttempts <= 1 ? now.Add(_lockoutWindow) : null),
            (_, existing) =>
            {
                if (existing.LockedUntil.HasValue && existing.LockedUntil.Value <= now)
                {
                    return new AttemptState(1, null);
                }

                var count = existing.Count + 1;
                var lockedUntil = count >= maxFailedAttempts ? now.Add(_lockoutWindow) : existing.LockedUntil;
                return new AttemptState(count, lockedUntil);
            });
    }

    public void Reset(string key) => _attempts.TryRemove(key, out _);

    private sealed record AttemptState(int Count, DateTimeOffset? LockedUntil);
}
