using CarService.Contracts;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;

namespace CarService.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class ModuleAccessTests(DatabaseFixture fixture)
{
    private readonly TestData data = new(fixture);

    [Fact]
    public async Task Login_WithWrongPassword_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var login = fixture.Get<ISessionContext>().CurrentUser!.Login;
        fixture.Get<IAuthService>().Logout();

        var result = await fixture.Get<IAuthService>().LoginAsync(new LoginRequest(login, "wrong-password"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.InvalidCredentials, result.Error!.ErrorCode);
        Assert.Null(fixture.Get<ISessionContext>().CurrentUser);
    }

    [Fact]
    public async Task Manager_CannotDeleteCustomer()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();

        var result = await fixture.Get<ICustomerService>().DeleteAsync(customer.Id, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task Administrator_CannotDeleteCustomerWithVehicle()
    {
        await data.SignInAsync(UserRole.Administrator);
        var customer = await data.CreateCustomerAsync();
        await data.CreateVehicleAsync(customer.Id);

        var result = await fixture.Get<ICustomerService>().DeleteAsync(customer.Id, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.HasDependencies, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task Administrator_DeletesCustomerWithoutDependencies()
    {
        await data.SignInAsync(UserRole.Administrator);
        var customer = await data.CreateCustomerAsync();

        var result = await fixture.Get<ICustomerService>().DeleteAsync(customer.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Vehicle_DuplicatePlate_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var first = await data.CreateVehicleAsync(customer.Id);

        var duplicate = await fixture.Get<IVehicleService>().CreateAsync(
            new SaveVehicleRequest(customer.Id, "Lada", "Vesta", first.RegistrationNumber.ToLowerInvariant(), 2021), CancellationToken.None);

        Assert.False(duplicate.IsSuccess);
        Assert.Equal(ErrorCodes.Conflict, duplicate.Error!.ErrorCode);
    }

    [Fact]
    public async Task CreateUser_ByManager_IsForbidden()
    {
        await data.SignInAsync(UserRole.Manager);

        var result = await fixture.Get<IUserService>().CreateAsync(
            new CreateUserRequest(TestData.Unique("u"), "Новый сотрудник", "Password-2026", UserRole.Manager), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error!.ErrorCode);
    }
}
