using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Data;

public sealed class DatabaseInitializer(
    IDbContextFactory<CarServiceDbContext> factory,
    DatabaseSettings settings,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var created = await db.Database.EnsureCreatedAsync(cancellationToken);
        logger.LogInformation("База {Database} готова, создана заново: {Created}", settings.Database, created);

        if (created && settings.SeedDemoData)
        {
            await DemoDataSeeder.SeedAsync(db, cancellationToken);
            logger.LogInformation("Добавлены демонстрационные данные");
        }
    }
}
