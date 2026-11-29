using CarService.Contracts;
using CarService.Modules.Orders;
using CarService.Modules.Reports;

namespace CarService.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class DashboardTests(DatabaseFixture fixture)
{
    private readonly TestData data = new(fixture);

    [Fact]
    public async Task Dashboard_CountsIssuedOrderInCurrentMonthRevenue()
    {
        await data.SignInAsync(UserRole.Manager);
        var orders = fixture.Get<IServiceOrderService>();
        var dashboard = fixture.Get<IDashboardService>();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var before = await dashboard.GetAsync(today, CancellationToken.None);

        var customer = await data.CreateCustomerAsync();
        var vehicle = await data.CreateVehicleAsync(customer.Id);
        var order = (await orders.CreateAsync(new CreateServiceOrderRequest(customer.Id, vehicle.Id, "Замена масла", today), CancellationToken.None)).Value!;
        await orders.AddWorkAsync(order.Order.Id, new AddWorkItemRequest("Замена масла", null, 1500m), CancellationToken.None);
        foreach (var status in new[] { "InProgress", "Completed", "Issued" })
        {
            await orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest(status), CancellationToken.None);
        }

        var after = await dashboard.GetAsync(today, CancellationToken.None);

        Assert.Equal(before.RevenueThisMonth + 1500m, after.RevenueThisMonth);
        Assert.Equal(before.ClosedThisMonth + 1, after.ClosedThisMonth);
        Assert.Equal(6, after.Months.Count);
    }
}
