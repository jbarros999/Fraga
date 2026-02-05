using System;

namespace FinanceProcessor.Worker.Contracts;

public record FinancialEvent
{
    public Guid EventId { get; init; }
    public Guid AccountId { get; init; }
    public string Type { get; init; } = default!; // CREDIT | DEBIT
    public decimal Amount { get; init; }
    public DateTime OccurredAt { get; init; }
}
