using Npgsql;
using Schoolly.Identity.Contracts;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// Authenticates users, resolves school membership, branch scope, and effective permissions,
/// and issues short-lived access tokens + hashed rotating refresh tokens using the school_auth role.
/// </summary>
public sealed class AuthService
{
    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);

    public async Task<LoginResponse?> LoginAsync(
        NpgsqlConnection connection,
        LoginRequest request,
        string signingKey,
        string issuer,
        string audience,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return null;
        }

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_auth;", connection, tx))
        {
            await setRole.ExecuteNonQueryAsync(cancellationToken);
        }

        Guid userId;
        string? passwordHash;
        bool isActive;

        await using (var userCmd = new NpgsqlCommand(
            "SELECT id, password_hash, is_active FROM platform.users WHERE lower(email) = lower(@email) LIMIT 1;",
            connection, tx))
        {
            userCmd.Parameters.AddWithValue("email", request.Email.Trim());
            await using var reader = await userCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            userId = reader.GetGuid(0);
            passwordHash = reader.IsDBNull(1) ? null : reader.GetString(1);
            isActive = reader.GetBoolean(2);
        }

        if (!isActive || passwordHash is null || !PasswordHasher.Verify(request.Password, passwordHash))
        {
            return null;
        }

        // Resolve membership (requested school or first active school).
        Guid schoolId;
        bool allCampuses;

        var memSql = request.SchoolId.HasValue
            ? "SELECT school_id, all_campuses FROM app.school_memberships WHERE user_id = @userId AND school_id = @schoolId AND status = 'active' LIMIT 1;"
            : "SELECT school_id, all_campuses FROM app.school_memberships WHERE user_id = @userId AND status = 'active' ORDER BY joined_at LIMIT 1;";

        await using (var memCmd = new NpgsqlCommand(memSql, connection, tx))
        {
            memCmd.Parameters.AddWithValue("userId", userId);
            if (request.SchoolId.HasValue)
            {
                memCmd.Parameters.AddWithValue("schoolId", request.SchoolId.Value);
            }

            await using var reader = await memCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            schoolId = reader.GetGuid(0);
            allCampuses = reader.GetBoolean(1);
        }

        // Switch to school_app context to resolve branch access & permissions under RLS.
        await using (var setAppRole = new NpgsqlCommand("RESET ROLE; SET LOCAL ROLE school_app;", connection, tx))
        {
            await setAppRole.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var setApp = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @schoolId, true), " +
            "set_config('app.user_id', @userId, true), " +
            "set_config('app.campus_scope', 'all', true);", connection, tx))
        {
            setApp.Parameters.AddWithValue("schoolId", schoolId.ToString());
            setApp.Parameters.AddWithValue("userId", userId.ToString());
            await setApp.ExecuteNonQueryAsync(cancellationToken);
        }

        var campusIds = new List<Guid>();
        if (!allCampuses)
        {
            await using var campusCmd = new NpgsqlCommand(
                "SELECT campus_id FROM app.user_campus_access WHERE user_id = @userId;", connection, tx);
            campusCmd.Parameters.AddWithValue("userId", userId);
            await using var reader = await campusCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                campusIds.Add(reader.GetGuid(0));
            }
        }

        var permissions = new List<string>();
        await using (var permCmd = new NpgsqlCommand(
            """
            SELECT DISTINCT rp.permission, rp.scope
            FROM app.user_roles ur
            JOIN app.role_permissions rp
              ON rp.school_id = ur.school_id AND rp.role_id = ur.role_id
            WHERE ur.user_id = @userId
              AND (ur.starts_at IS NULL OR ur.starts_at <= now())
              AND (ur.expires_at IS NULL OR ur.expires_at > now());
            """, connection, tx))
        {
            permCmd.Parameters.AddWithValue("userId", userId);
            await using var reader = await permCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                permissions.Add($"{reader.GetString(0)}:{reader.GetString(1)}");
            }
        }

        var refreshToken = JwtTokenService.CreateRefreshToken();
        var refreshHash = JwtTokenService.HashRefreshToken(refreshToken);

        await using (var resetAuth = new NpgsqlCommand("RESET ROLE; SET LOCAL ROLE school_auth;", connection, tx))
        {
            await resetAuth.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insertRefresh = new NpgsqlCommand(
            "INSERT INTO platform.refresh_tokens (user_id, token_hash, expires_at) " +
            "VALUES (@userId, @tokenHash, now() + interval '30 days');", connection, tx))
        {
            insertRefresh.Parameters.AddWithValue("userId", userId);
            insertRefresh.Parameters.AddWithValue("tokenHash", refreshHash);
            await insertRefresh.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        var accessToken = JwtTokenService.CreateAccessToken(
            signingKey, issuer, audience, userId, schoolId, allCampuses, campusIds, permissions, AccessTokenLifetime);

        return new LoginResponse(
            accessToken,
            refreshToken,
            (int)AccessTokenLifetime.TotalSeconds,
            userId,
            schoolId,
            allCampuses,
            campusIds);
    }

    public async Task<LoginResponse?> RotateRefreshTokenAsync(
        NpgsqlConnection connection,
        string refreshToken,
        string signingKey,
        string issuer,
        string audience,
        Guid? schoolId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        var tokenHash = JwtTokenService.HashRefreshToken(refreshToken);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_auth;", connection, tx))
        {
            await setRole.ExecuteNonQueryAsync(cancellationToken);
        }

        Guid tokenId;
        Guid userId;

        await using (var findCmd = new NpgsqlCommand(
            """
            SELECT id, user_id
            FROM platform.refresh_tokens
            WHERE token_hash = @hash
              AND revoked_at IS NULL
              AND expires_at > now()
            LIMIT 1;
            """, connection, tx))
        {
            findCmd.Parameters.AddWithValue("hash", tokenHash);
            await using var reader = await findCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            tokenId = reader.GetGuid(0);
            userId = reader.GetGuid(1);
        }

        // Revoke the old token (rotation prevents replay).
        await using (var revokeCmd = new NpgsqlCommand(
            "UPDATE platform.refresh_tokens SET revoked_at = now() WHERE id = @id;", connection, tx))
        {
            revokeCmd.Parameters.AddWithValue("id", tokenId);
            await revokeCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        var newRefresh = JwtTokenService.CreateRefreshToken();
        var newHash = JwtTokenService.HashRefreshToken(newRefresh);

        await using (var insertCmd = new NpgsqlCommand(
            "INSERT INTO platform.refresh_tokens (user_id, token_hash, expires_at) " +
            "VALUES (@userId, @hash, now() + interval '30 days');", connection, tx))
        {
            insertCmd.Parameters.AddWithValue("userId", userId);
            insertCmd.Parameters.AddWithValue("hash", newHash);
            await insertCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        Guid resolvedSchoolId;
        bool allCampuses;
        var memSql = schoolId.HasValue
            ? "SELECT school_id, all_campuses FROM app.school_memberships WHERE user_id = @userId AND school_id = @schoolId AND status = 'active' LIMIT 1;"
            : "SELECT school_id, all_campuses FROM app.school_memberships WHERE user_id = @userId AND status = 'active' ORDER BY joined_at LIMIT 1;";

        await using (var memCmd = new NpgsqlCommand(memSql, connection, tx))
        {
            memCmd.Parameters.AddWithValue("userId", userId);
            if (schoolId.HasValue)
            {
                memCmd.Parameters.AddWithValue("schoolId", schoolId.Value);
            }

            await using var reader = await memCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            resolvedSchoolId = reader.GetGuid(0);
            allCampuses = reader.GetBoolean(1);
        }

        await tx.CommitAsync(cancellationToken);

        var accessToken = JwtTokenService.CreateAccessToken(
            signingKey, issuer, audience, userId, resolvedSchoolId, allCampuses, [], [], AccessTokenLifetime);

        return new LoginResponse(
            accessToken,
            newRefresh,
            (int)AccessTokenLifetime.TotalSeconds,
            userId,
            resolvedSchoolId,
            allCampuses,
            []);
    }
}
