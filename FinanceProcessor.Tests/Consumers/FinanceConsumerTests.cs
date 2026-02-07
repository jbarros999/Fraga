using FinanceProcessor.Tests.Infrastructure;
using FinanceProcessor.Worker.Consumers;
using FinanceProcessor.Worker.Contracts;
using FinanceProcessor.Worker.Persistence.DbContext;
using FinanceProcessor.Worker.Persistence.Entities;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinanceProcessor.Tests.Consumers
{
    public class FinancialEventConsumerTests : IClassFixture<ConsumerTestFixture>
    {
        private readonly ConsumerTestFixture _fixture;

        public FinancialEventConsumerTests(ConsumerTestFixture fixture)
        {
            _fixture = fixture;
            _fixture.InitializeAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public async Task Duplicate_event_should_not_be_processed()
        {
            var db = _fixture.Db;

            var factory = _fixture.Provider
                .GetRequiredService<IDbContextFactory<FinanceDbContext>>();

            var eventId = Guid.NewGuid();
            var accountId = Guid.NewGuid();

            // setup
            db.InboxEvents.Add(new InboxEvent
            {
                EventId = eventId,
                AccountId = accountId,
                EventType = "CREDIT",
                OccurredAt = DateTime.UtcNow,
                Status = "Processed",
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            await _fixture.Harness.Bus.Publish(new FinancialEvent
            {
                EventId = eventId,
                AccountId = accountId,
                Type = "CREDIT",
                Amount = 100,
                OccurredAt = DateTime.UtcNow
            });

            var consumerHarness =
                _fixture.Provider.GetRequiredService<IConsumerTestHarness<FinancialEventConsumer>>();

            await WaitForConsumption(consumerHarness, e => e.EventId == eventId);

            await using var readDb = await factory.CreateDbContextAsync();

            var inboxCount = await readDb.InboxEvents
                .AsNoTracking()
                .CountAsync(e => e.EventId == eventId);

            Assert.Equal(1, inboxCount);
        }

        [Fact]
        public async Task Account_balance_should_accumulate_multiple_events()
        {
            var factory = _fixture.Provider
                .GetRequiredService<IDbContextFactory<FinanceDbContext>>();
            var accountId = Guid.NewGuid();

            var ev1 = Guid.NewGuid();
            var ev2 = Guid.NewGuid();

            await _fixture.Harness.Bus.Publish(new FinancialEvent
            {
                EventId = ev1,
                AccountId = accountId,
                Type = "CREDIT",
                Amount = 100,
                OccurredAt = DateTime.UtcNow
            });

            await _fixture.Harness.Bus.Publish(new FinancialEvent
            {
                EventId = ev2,
                AccountId = accountId,
                Type = "DEBIT",
                Amount = 40,
                OccurredAt = DateTime.UtcNow
            });

            var consumerHarness =
                _fixture.Provider.GetRequiredService<IConsumerTestHarness<FinancialEventConsumer>>();

            await WaitForConsumption(consumerHarness, e => e.EventId == ev1);
            await WaitForConsumption(consumerHarness, e => e.EventId == ev2);

            var inbox1 = await WaitForInbox(factory, ev1);
            var inbox2 = await WaitForInbox(factory, ev2);

            Assert.Equal("Processed", inbox1.Status);
            Assert.Equal("Processed", inbox2.Status);

            await using var db = await factory.CreateDbContextAsync();

            var accounts = await db.Accounts
                .Where(a => a.AccountId == accountId)
                .ToListAsync();

            Assert.Single(accounts);
            Assert.Equal(60, accounts[0].Balance);
        }

        [Fact]
        public async Task Invalid_event_should_mark_inbox_event_as_failed_and_not_change_balance()
        {
            var factory = _fixture.Provider
                .GetRequiredService<IDbContextFactory<FinanceDbContext>>();

            var accountId = Guid.NewGuid();
            var eventId = Guid.NewGuid();

            await _fixture.Harness.Bus.Publish(new FinancialEvent
            {
                EventId = eventId,
                AccountId = accountId,
                Type = "INVALID",
                Amount = 100,
                OccurredAt = DateTime.UtcNow
            });

            var consumerHarness =
                _fixture.Provider.GetRequiredService<IConsumerTestHarness<FinancialEventConsumer>>();

            await WaitForConsumption(consumerHarness, e => e.EventId == eventId);

            var inbox = await WaitForInbox(factory, eventId);

            Assert.Equal("Failed", inbox.Status);

            await using var readDb = await factory.CreateDbContextAsync();

            var accountExists = await readDb.Accounts
                .AsNoTracking()
                .AnyAsync(a => a.AccountId == accountId);

            Assert.False(accountExists);
        }

        [Fact]
        public async Task Account_balance_should_be_correct_with_concurrent_events()
        {
            var factory = _fixture.Provider
                .GetRequiredService<IDbContextFactory<FinanceDbContext>>();

            var accountId = Guid.NewGuid();

            var events = Enumerable.Range(0, 10)
                .Select(_ => new FinancialEvent
                {
                    EventId = Guid.NewGuid(),
                    AccountId = accountId,
                    Type = "CREDIT",
                    Amount = 10,
                    OccurredAt = DateTime.UtcNow
                })
                .ToList();

            await Task.WhenAll(events.Select(e => _fixture.Harness.Bus.Publish(e)));

            var consumerHarness =
                _fixture.Provider.GetRequiredService<IConsumerTestHarness<FinancialEventConsumer>>();

            foreach (var e in events)
                await WaitForConsumption(consumerHarness, x => x.EventId == e.EventId);

            var inboxes = new List<InboxEvent>();
            foreach (var e in events)
                inboxes.Add(await WaitForInbox(factory, e.EventId));

            Assert.All(inboxes, i =>
                Assert.Contains(i.Status, new[] { "Processed", "Failed" }));

            await using var readDb = await factory.CreateDbContextAsync();

            var account = await readDb.Accounts
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.AccountId == accountId);

            Assert.NotNull(account);

            var expectedBalance = inboxes.Count(i => i.Status == "Processed") * 10;
            Assert.Equal(expectedBalance, account.Balance);
        }

        private static async Task WaitForConsumption(
            IConsumerTestHarness<FinancialEventConsumer> harness,
            Func<FinancialEvent, bool> predicate,
            int expectedCount = 1,
            int retries = 30,
            int delayMs = 100)
        {
            for (int i = 0; i < retries; i++)
            {
                var count = harness.Consumed
                    .Select<FinancialEvent>()
                    .Count(x => predicate(x.Context.Message));

                if (count >= expectedCount)
                    return;

                await Task.Delay(delayMs);
            }

            throw new TimeoutException("Consumer did not process expected messages.");
        }

        private static async Task<InboxEvent> WaitForInbox(
            IDbContextFactory<FinanceDbContext> factory,
            Guid eventId,
            int retries = 30,
            int delayMs = 100)
        {
            for (int i = 0; i < retries; i++)
            {
                await using var db = await factory.CreateDbContextAsync();

                var inbox = await db.InboxEvents
                    .AsNoTracking()
                    .SingleOrDefaultAsync(e => e.EventId == eventId);

                if (inbox != null && inbox.Status != "InProgress")
                    return inbox;

                await Task.Delay(delayMs);
            }

            throw new TimeoutException(
                $"InboxEvent {eventId} did not finish processing.");
        }
    }
}
