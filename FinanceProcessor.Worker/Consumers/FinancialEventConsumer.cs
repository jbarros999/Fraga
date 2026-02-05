using FinanceProcessor.Worker.Contracts;
using FinanceProcessor.Worker.Persistence.DbContext;
using FinanceProcessor.Worker.Persistence.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace FinanceProcessor.Worker.Consumers;

public class FinancialEventConsumer : IConsumer<FinancialEvent>
{
    private readonly ILogger<FinancialEventConsumer> _logger;

    public FinancialEventConsumer(ILogger<FinancialEventConsumer> logger)
    {
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<FinancialEvent> context)
    {
        var message = context.Message;

        await using var scope = context.GetPayload<IServiceProvider>()
                                       .CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();

        var exists = await db.InboxEvents
            .AnyAsync(e => e.EventId == message.EventId);

        if (exists)
        {
            _logger.LogWarning(
                "Duplicate event detected. EventId: {EventId}",
                message.EventId);
            return;
        }

        var inboxEvent = new InboxEvent
        {
            EventId = message.EventId,
            AccountId = message.AccountId,
            EventType = message.Type,
            OccurredAt = message.OccurredAt,
            Status = "InProgress",
            CreatedAt = DateTime.UtcNow
        };

        db.InboxEvents.Add(inboxEvent);

        try
        {
            using var transaction = await db.Database.BeginTransactionAsync();

            var account = await db.Accounts
                .SingleOrDefaultAsync(a => a.AccountId == message.AccountId);

            if (account == null)
            {
                account = new Account
                {
                    AccountId = message.AccountId,
                    Balance = 0m
                };

                db.Accounts.Add(account);
            }

            if (message.Type == "CREDIT")
            {
                account.Balance += message.Amount;
            }
            else if (message.Type == "DEBIT")
            {
                account.Balance -= message.Amount;
            }
            else
            {
                throw new InvalidOperationException("Invalid event type");
            }

            await db.SaveChangesAsync();

            inboxEvent.Status = "Processed";
            inboxEvent.ProcessedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();

            await transaction.CommitAsync();

        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(
                ex,
                "Concurrency conflict for EventId {EventId}",
                message.EventId);
        }
        catch (Exception ex)
        {
            inboxEvent.Status = "Failed";
            inboxEvent.Error = ex.Message;

            await db.SaveChangesAsync();
            throw;
        }
    }
}
