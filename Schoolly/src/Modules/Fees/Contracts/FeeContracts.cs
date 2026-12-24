using Schoolly.Fees.Domain;

namespace Schoolly.Fees.Contracts;

public sealed record FeeLineItem(
    string Description,
    decimal Amount,
    string Currency = "PKR");

public sealed record IssueInvoiceRequest(
    Guid CampusId,
    Guid StudentId,
    DateOnly DueDate,
    string IdempotencyKey,
    IReadOnlyList<FeeLineItem> Lines);

public sealed record RecordPaymentRequest(
    Guid CampusId,
    Guid InvoiceId,
    decimal Amount,
    string Currency,
    string Method,
    string IdempotencyKey,
    string? ReferenceNo = null);

public sealed record InvoiceSummaryDto(
    Guid Id,
    Guid SchoolId,
    Guid CampusId,
    Guid StudentId,
    string InvoiceNo,
    decimal TotalAmount,
    decimal BalanceDue,
    string Currency,
    string Status,
    DateOnly DueDate);
