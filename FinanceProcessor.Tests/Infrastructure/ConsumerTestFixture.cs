using FinanceProcessor.Worker.Consumers;
using FinanceProcessor.Worker.Persistence.DbContext;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceProcessor.Tests.Infrastructure;

public class ConsumerTestFixture : IAsyncDisposable
{
    public IServiceProvider Provider { get; }
    public ITestHarness Harness { get; }
    public FinanceDbContext Db { get; }

    private const string ConnectionString =
        "Host=localhost;Port=5432;Database=finance_test;Username=test;Password=test";

    private readonly IServiceScope _scope;

    public ConsumerTestFixture()
    {
        var services = new ServiceCollection();

        // EF PostgreSQL

        services.AddDbContextFactory<FinanceDbContext>(options =>
        {
            options.UseNpgsql(ConnectionString);
        });

        services.AddDbContext<FinanceDbContext>(opt =>
            opt.UseNpgsql(ConnectionString));

        // Logger
        services.AddLogging();

        // MassTransit Test Harness
        services.AddMassTransitTestHarness(cfg =>
        {
            cfg.AddConsumer<FinancialEventConsumer>();

            cfg.UsingInMemory((context, busCfg) =>
            {
                busCfg.ReceiveEndpoint("finance-events", ep =>
                {
                    ep.ConfigureConsumer<FinancialEventConsumer>(context);
                    ep.ConcurrentMessageLimit = 1;
                });
            });
        });

        Provider = services.BuildServiceProvider(true);

        // cria escopo para resolver serviços Scoped
        _scope = Provider.CreateScope();

        Db = _scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
        Harness = _scope.ServiceProvider.GetRequiredService<ITestHarness>();

        // garante que o banco esteja criado
        Db.Database.EnsureCreated();
    }

    public async Task InitializeAsync()
    {
        await Harness.Start();
    }

    public async ValueTask DisposeAsync()
    {
        await Harness.Stop();
        await Db.DisposeAsync();
        _scope.Dispose();
    }
}