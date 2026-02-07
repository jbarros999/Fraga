using FinanceProcessor.Worker.Persistence.DbContext;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Formatting.Compact;
using Serilog.Events;

namespace FinanceProcessor.Worker
{
    public static class Program
    {
        public static void Main(string[] args)
        {
            var builder = Host.CreateDefaultBuilder(args);

            // ---------- Logging ----------
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("System", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("service", "finance-processor")
                .WriteTo.Console(new RenderedCompactJsonFormatter())
                .WriteTo.File(
                    new RenderedCompactJsonFormatter(),
                    "/logs/finance-processor.log",
                    rollingInterval: RollingInterval.Day,
                    shared: true)
                .CreateLogger();

            builder.ConfigureServices((context, services) =>
            {
                // ---------- EF Core ----------
                var postgresHost = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "postgres";
                var postgresDb = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? "finance";
                var postgresUser = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "finance_user";
                var postgresPass = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ?? "finance_pass";

                var connectionString = $"Host={postgresHost};Database={postgresDb};Username={postgresUser};Password={postgresPass}";
                services.AddDbContext<FinanceDbContext>(options => options.UseNpgsql(connectionString));

                // ---------- MassTransit + RabbitMQ ----------
                var rabbitHost = Environment.GetEnvironmentVariable("RabbitMQ__Host") ?? "rabbitmq";
                var rabbitUser = Environment.GetEnvironmentVariable("RabbitMQ__Username") ?? "guest";
                var rabbitPass = Environment.GetEnvironmentVariable("RabbitMQ__Password") ?? "guest";

                services.AddMassTransit(x =>
                {
                    x.AddConsumer<Consumers.FinancialEventConsumer>();

                    x.UsingRabbitMq((ctx, cfg) =>
                    {
                        cfg.Host(rabbitHost, "/", h =>
                        {
                            h.Username(rabbitUser);
                            h.Password(rabbitPass);
                        });

                        cfg.ReceiveEndpoint("financial-events", e =>
                        {
                            e.ConfigureConsumer<Consumers.FinancialEventConsumer>(ctx);
                        });
                    });
                });

                // ---------- Hosted Worker ----------
                services.AddHostedService<Worker>();
            })
            .UseSerilog();

            var host = builder.Build();

            // ---------- Aplica migrations automaticamente ----------
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
                Console.WriteLine("⚡ Aplicando migrations...");
                db.Database.Migrate();
                Console.WriteLine("⚡ Migrations aplicadas com sucesso.");
            }

            // ---------- Roda o Worker ----------
            Log.Information("Iniciando o Finance Processor Worker...");
            host.Run();
        }
    }
}
