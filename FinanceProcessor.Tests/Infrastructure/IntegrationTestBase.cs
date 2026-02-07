using FinanceProcessor.Worker.Persistence.DbContext;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinanceProcessor.Tests.Infrastructure;

public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected FinanceDbContext Db = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseNpgsql(
                "Host=localhost;Port=55432;Database=finance_test;Username=test;Password=test")
            .Options;

        Db = new FinanceDbContext(options);

        await Db.Database.EnsureDeletedAsync();
        await Db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Db.Database.EnsureDeletedAsync();
        await Db.DisposeAsync();
    }
}
