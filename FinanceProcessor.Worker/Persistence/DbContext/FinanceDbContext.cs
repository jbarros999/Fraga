using Microsoft.EntityFrameworkCore;
using FinanceProcessor.Worker.Persistence.Entities;

namespace FinanceProcessor.Worker.Persistence.DbContext;

public class FinanceDbContext : Microsoft.EntityFrameworkCore.DbContext
{
    public FinanceDbContext(DbContextOptions<FinanceDbContext> options)
        : base(options)
    {
    }

    public DbSet<InboxEvent> InboxEvents => Set<InboxEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxEvent>(entity =>
        {
            entity.ToTable("inbox_events");

            entity.HasKey(e => e.EventId);

            entity.Property(e => e.Status)
                  .IsRequired();

            entity.HasIndex(e => e.EventId)
                  .IsUnique();
        });
    }
}
