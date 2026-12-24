using Schoolly.Identity.Contracts;

namespace Schoolly.Identity.Domain;

/// <summary>
/// Pure maker-checker approval state machine (ACCESS-CONTROL.md §7).
/// Nobody may approve or reject a request they created.
/// </summary>
public static class ApprovalEngine
{
    public static ApprovalDecisionResult Decide(ApprovalRequestDto request, Guid approverUserId, bool approve)
    {
        if (!string.Equals(request.Status, "pending", StringComparison.OrdinalIgnoreCase))
        {
            return new(false, request.Status, "approval_already_decided");
        }

        if (request.RequestedBy == approverUserId)
        {
            return new(false, request.Status, "self_approval_forbidden");
        }

        return new(true, approve ? "approved" : "rejected");
    }
}
