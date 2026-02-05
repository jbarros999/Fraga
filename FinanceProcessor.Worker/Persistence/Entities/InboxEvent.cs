using System;

namespace FinanceProcessor.Worker.Persistence.Entities;

public class InboxEvent
{
    public Guid EventId { get; set; }

    public Guid AccountId { get; set; }

    public string EventType { get; set; } = default!;

    public DateTime OccurredAt { get; set; }

    public string Status { get; set; } = default!; // InProgress | Processed | Failed

    public DateTime CreatedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public string? Error { get; set; }
}
