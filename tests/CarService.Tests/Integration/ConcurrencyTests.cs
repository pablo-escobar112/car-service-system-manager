using CarService.Contracts;
using CarService.Modules.Orders;
using CarService.Modules.Parts;

namespace CarService.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class ConcurrencyTests(DatabaseFixture fixture)
{
    private readonly TestData data = new(fixture);

    private async Task<int> StockOfAsync(PartDto part)
    {
        var parts = await fixture.Get<IPartService>().ListAsync(part.Article, false, CancellationToken.None);
        return parts.First(p => p.Id == part.Id).Stock;
    }

    [Fact]
    public async Task ParallelAddPart_NeverOversellsStock()
    {
        await data.SignInAsync(UserRole.Manager);
        var orders = fixture.Get<IServiceOrderService>();
        var customer = await data.CreateCustomerAsync();
        var vehicle = await data.CreateVehicleAsync(customer.Id);
        var order = (await orders.CreateAsync(
            new CreateServiceOrderRequest(customer.Id, vehicle.Id, "Parallel add", DateOnly.FromDateTime(DateTime.Today)),
            CancellationToken.None)).Value!;
        var part = await data.CreatePartAsync(5);

        var results = await Task.WhenAll(
            orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 3), CancellationToken.None),
            orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 3), CancellationToken.None));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.Equal(2, await StockOfAsync(part));
    }
}
