using CarService.Contracts;
using CarService.Modules.Orders;
using CarService.Modules.Vehicles;

namespace CarService.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class DefectRegressionTests(DatabaseFixture fixture)
{
    private readonly TestData data = new(fixture);

    [Fact]
    public async Task Vehicle_PlateInLatinAndCyrillic_IsDuplicate()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var vehicles = fixture.Get<IVehicleService>();
        var latin = "M" + Random.Shared.Next(100, 999) + "OP77";
        var cyrillic = latin.Replace('M', 'М').Replace('O', 'О').Replace('P', 'Р');

        var first = await vehicles.CreateAsync(new SaveVehicleRequest(customer.Id, "Kia", "Rio", latin, 2020), CancellationToken.None);
        var second = await vehicles.CreateAsync(new SaveVehicleRequest(customer.Id, "Kia", "Rio", cyrillic, 2020), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.False(second.IsSuccess);
    }

    [Fact]
    public async Task Vehicle_PlateIsStoredInCyrillic()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var latin = "a" + Random.Shared.Next(100, 999) + "bc134";

        var created = await fixture.Get<IVehicleService>().CreateAsync(new SaveVehicleRequest(customer.Id, "Lada", "Vesta", latin, 2021), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.All(created.Value!.RegistrationNumber.Where(char.IsLetter), c => Assert.InRange(c, 'А', 'я'));
    }

    [Fact]
    public async Task AddPart_UsesCatalogPrice_NotRequestPrice()
    {
        await data.SignInAsync(UserRole.Administrator);
        var customer = await data.CreateCustomerAsync();
        var vehicle = await data.CreateVehicleAsync(customer.Id);
        var orders = fixture.Get<IServiceOrderService>();
        var order = (await orders.CreateAsync(new CreateServiceOrderRequest(customer.Id, vehicle.Id, "Проверка", DateOnly.FromDateTime(DateTime.Today)), CancellationToken.None)).Value!;
        var part = await data.CreatePartAsync(10, 1000m);

        var result = await orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 1, 1m), CancellationToken.None);

        Assert.Equal(1000m, result.Value!.Order.PartsTotal);
    }

    [Fact]
    public async Task CreateOrder_WithFutureDate_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var vehicle = await data.CreateVehicleAsync(customer.Id);
        var future = DateOnly.FromDateTime(DateTime.Today.AddYears(3));

        var result = await fixture.Get<IServiceOrderService>().CreateAsync(new CreateServiceOrderRequest(customer.Id, vehicle.Id, "Проверка", future), CancellationToken.None);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task VehicleSearch_FindsCyrillicPlateByLatinInput()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var vehicles = fixture.Get<IVehicleService>();
        var digits = Random.Shared.Next(100, 999);
        var created = await vehicles.CreateAsync(new SaveVehicleRequest(customer.Id, "Kia", "Rio", $"X{digits}KH77", 2020), CancellationToken.None);

        var found = await vehicles.ListAsync(null, $"x{digits}kh", CancellationToken.None);

        Assert.Contains(found, v => v.Id == created.Value!.Id);
    }
}
