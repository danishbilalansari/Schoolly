namespace Schoolly.Identity.Contracts;

public sealed record RoleDto(Guid Id, Guid SchoolId, string Name, bool IsSystem);
public sealed record CreateRoleRequest(string Name, IReadOnlyList<string> Permissions);
public sealed record AssignRoleRequest(Guid UserId, Guid RoleId, Guid? CampusId = null, DateTimeOffset? ExpiresAt = null);
public sealed record SetCampusAccessRequest(Guid UserId, bool AllCampuses, IReadOnlyList<Guid> CampusIds);
public sealed record PermissionOverrideRequest(Guid UserId, string PermissionCode, string Effect, string Reason, DateTimeOffset? ExpiresAt = null);

public sealed record ApprovalRequestDto(Guid Id, string ResourceType, Guid ResourceId, Guid RequestedBy, string Status, string Reason);
public sealed record ApprovalDecisionResult(bool Allowed, string Status, string? ErrorCode = null);

public sealed record AuditLogDto(Guid Id, Guid SchoolId, Guid? UserId, string Action, string EntityType, Guid? EntityId, DateTimeOffset OccurredAt);
