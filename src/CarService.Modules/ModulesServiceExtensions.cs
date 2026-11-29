using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Orders;
using CarService.Modules.Parts;
using CarService.Modules.Reports;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;
using Microsoft.Extensions.DependencyInjection;

namespace CarService.Modules;

public static class ModulesServiceExtensions
{
    public static IServiceCollection AddCarServiceModules(this IServiceCollection services)
    {
        services.AddSingleton<ISessionContext, SessionContext>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<ICustomerService, CustomerService>();
        services.AddSingleton<IVehicleService, VehicleService>();
        services.AddSingleton<IPartService, PartService>();
        services.AddSingleton<IServiceOrderService, ServiceOrderService>();
        services.AddSingleton<IDashboardService, DashboardService>();
        return services;
    }
}
