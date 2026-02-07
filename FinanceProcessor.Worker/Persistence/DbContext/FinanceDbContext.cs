using Microsoft.EntityFrameworkCore;
using FinanceProcessor.Worker.Persistence.Entities;

namespace FinanceProcessor.Worker.Persistence.DbContext;

public class FinanceDbContext : Microsoft.EntityFrameworkCore.DbContext
{
    public FinanceDbContext(DbContextOptions<FinanceDbContext> options)
        : base(options) { }

    public DbSet<InboxEvent> InboxEvents => Set<InboxEvent>();
    public DbSet<Account> Accounts => Set<Account>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxEvent>(entity =>
        {
            entity.ToTable("inbox_events");
            entity.HasKey(e => e.EventId);
            entity.Property(e => e.Status).IsRequired();
            entity.HasIndex(e => e.EventId).IsUnique();
        });

        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts");
            entity.HasKey(a => a.AccountId);
            entity.Property(a => a.Balance).IsRequired();
            entity.Property(a => a.RowVersion)
            .IsRowVersion()
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate();


        });
    }
}
