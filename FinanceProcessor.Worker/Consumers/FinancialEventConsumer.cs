using FinanceProcessor.Worker.Contracts;
using FinanceProcessor.Worker.Persistence.DbContext;
using FinanceProcessor.Worker.Persistence.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceProcessor.Worker.Consumers;

public class FinancialEventConsumer : IConsumer<FinancialEvent>
{
    private readonly ILogger<FinancialEventConsumer> _logger;
    private readonly FinanceDbContext _db;

    public FinancialEventConsumer(
        ILogger<FinancialEventConsumer> logger,
        FinanceDbContext db)
    {
        _logger = logger;
        _db = db;
    }

    public async Task Consume(ConsumeContext<FinancialEvent> context)
    {
        var message = context.Message;

        await using var transaction = await _db.Database.BeginTransactionAsync();

        InboxEvent inboxEvent = null;

        try
        {
            // 1. já processado?
            if (await _db.InboxEvents.AnyAsync(e => e.EventId == message.EventId))
            {
                _logger.LogWarning(
                    "Duplicate event detected. EventId: {EventId}",
                    message.EventId);

                return;
            }

            // 2. cria inbox dentro da transação
            inboxEvent = new InboxEvent
            {
                EventId = message.EventId,
                AccountId = message.AccountId,
                EventType = message.Type,
                OccurredAt = message.OccurredAt,
                Status = "InProgress",
                CreatedAt = DateTime.UtcNow
            };

            _db.InboxEvents.Add(inboxEvent);
            await _db.SaveChangesAsync();

            // 3. valida tipo
            if (message.Type != "CREDIT" && message.Type != "DEBIT")
            {
                inboxEvent.Status = "Failed";
                inboxEvent.Error = $"Invalid event type: {message.Type}";
                inboxEvent.ProcessedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                await transaction.CommitAsync();
                return;
            }

            // 4. carrega ou cria conta
            var account = await _db.Accounts
                .SingleOrDefaultAsync(a => a.AccountId == message.AccountId);

            if (account == null)
            {
                account = new Account
                {
                    AccountId = message.AccountId,
                    Balance = 0m
                };

                _db.Accounts.Add(account);

                try
                {
                    await _db.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (
                    ex.InnerException is PostgresException pgEx &&
                    pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
                {
                    // outra thread criou a conta
                    account = await _db.Accounts
                        .SingleAsync(a => a.AccountId == message.AccountId);
                }
            }

            // 5. aplica evento
            if (message.Type == "CREDIT")
                account.Balance += message.Amount;
            else
                account.Balance -= message.Amount;

            // 6. finaliza inbox
            inboxEvent.Status = "Processed";
            inboxEvent.ProcessedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing financial event {EventId}",
                message.EventId);

            if (inboxEvent != null)
            {
                inboxEvent.Status = "Failed";
                inboxEvent.Error = ex.Message;
                inboxEvent.ProcessedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
            }

            await transaction.CommitAsync();
        }
    }
}
