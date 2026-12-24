namespace Schoolly.Fees.Domain;

public sealed record RefundApprovalContext(
    decimal Amount,
    Guid RequestedBy,
    Guid ApproverId,
    decimal DualApprovalThreshold = 10_000m);

public sealed record FeePaymentAllocation(Guid InvoiceId, decimal AllocatedAmount);

/// <summary>
/// Pure fee allocation, refund maker-checker, and day-close reconciliation rules for Phase 05.
/// </summary>
public static class FeeRules
{
    public static IReadOnlyList<FeePaymentAllocation> AllocateOldestFirst(
        decimal paymentAmount,
        IReadOnlyList<(Guid InvoiceId, decimal BalanceDue)> openInvoices)
    {
        var remaining = decimal.Round(paymentAmount, 2, MidpointRounding.AwayFromZero);
        var allocations = new List<FeePaymentAllocation>();

        foreach (var (invoiceId, balanceDue) in openInvoices)
        {
            if (remaining <= 0m) break;
            if (balanceDue <= 0m) continue;

            var applied = Math.Min(remaining, balanceDue);
            allocations.Add(new(invoiceId, applied));
            remaining -= applied;
        }

        return allocations;
    }

    public static (bool Allowed, string? ErrorCode) CanApproveRefund(RefundApprovalContext ctx)
    {
        if (ctx.RequestedBy == ctx.ApproverId)
            return (false, "self_approval_forbidden");

        if (ctx.Amount <= 0m)
            return (false, "invalid_refund_amount");

        if (ctx.Amount >= ctx.DualApprovalThreshold)
            return (true, "requires_second_approver");

        return (true, null);
    }

    public static bool IsDayCloseBalanced(decimal openingCash, decimal cashCollected, decimal cashRefunded, decimal countedCash) =>
        decimal.Round(openingCash + cashCollected - cashRefunded, 2) == decimal.Round(countedCash, 2);
}
