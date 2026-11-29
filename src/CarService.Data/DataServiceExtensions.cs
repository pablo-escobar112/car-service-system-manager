using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarService.Data;

public static class DataServiceExtensions
{
    public static IServiceCollection AddCarServiceData(this IServiceCollection services, DatabaseSettings settings)
    {
        services.AddSingleton(settings);
        services.AddDbContextFactory<CarServiceDbContext>(options => options.UseNpgsql(settings.BuildConnectionString()));
        services.AddSingleton<DatabaseInitializer>();
        return services;
    }
}
