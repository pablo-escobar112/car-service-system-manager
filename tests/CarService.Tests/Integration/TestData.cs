using CarService.Contracts;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Parts;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;

namespace CarService.Tests.Integration;

internal sealed class TestData(DatabaseFixture fixture)
{
    private static int counter;

    public static string Unique(string prefix) => $"{prefix}{Interlocked.Increment(ref counter)}{Guid.NewGuid():N}"[..14];

    public async Task SignInAsync(UserRole role)
    {
        var session = fixture.Get<ISessionContext>();
        var users = fixture.Get<IUserService>();
        var login = Unique("user");
        var admin = fixture.Get<IAuthService>();

        session.SignIn(new UserDto(Guid.NewGuid(), "bootstrap", "Bootstrap", UserRole.Administrator, true));
        var created = await users.CreateAsync(new CreateUserRequest(login, "Тестовый пользователь", "Password-2026", role), CancellationToken.None);
        Assert.True(created.IsSuccess);
        session.SignOut();

        var result = await admin.LoginAsync(new LoginRequest(login, "Password-2026"), CancellationToken.None);
        Assert.True(result.IsSuccess);
    }

    public async Task<CustomerDto> CreateCustomerAsync()
    {
        var result = await fixture.Get<ICustomerService>().CreateAsync(
            new SaveCustomerRequest($"Клиент {Unique("c")}", "+7 905 111-22-33", null), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return result.Value!;
    }

    public async Task<VehicleDto> CreateVehicleAsync(Guid customerId)
    {
        var result = await fixture.Get<IVehicleService>().CreateAsync(
            new SaveVehicleRequest(customerId, "Kia", "Rio", $"А{Random.Shared.Next(100, 999)}ВС{Random.Shared.Next(10, 99)}{Unique("p")[..3]}", 2020), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return result.Value!;
    }

    public async Task<PartDto> CreatePartAsync(int stock, decimal price = 500m)
    {
        var result = await fixture.Get<IPartService>().CreateAsync(
            new SavePartRequest(Unique("ART"), "Тестовая запчасть", price, stock, 1), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return result.Value!;
    }
}
