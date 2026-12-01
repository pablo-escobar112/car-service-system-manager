using CarService.Data;
using CarService.Modules;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Orders;
using CarService.Modules.Parts;
using CarService.Modules.Reports;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CarService.Tests.Integration;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private ServiceProvider? provider;

    public IServiceProvider Services => provider!;

    public async Task InitializeAsync()
    {
        var settings = new DatabaseSettings
        {
            Host = Environment.GetEnvironmentVariable("CARSERVICE_TEST_HOST") ?? "localhost",
            Database = "carservice_tests"
        };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCarServiceData(settings);
        services.AddCarServiceModules();
        provider = services.BuildServiceProvider();

        var factory = provider.GetRequiredService<IDbContextFactory<CarServiceDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        if (provider is null)
        {
            return;
        }

        var factory = provider.GetRequiredService<IDbContextFactory<CarServiceDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.EnsureDeletedAsync();
        }

        await provider.DisposeAsync();
    }

    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "database";
}
