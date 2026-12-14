using CarService.Contracts;
using CarService.Modules.Common;
using CarService.Modules.Orders;
using CarService.Modules.Parts;

namespace CarService.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class OrderFlowTests(DatabaseFixture fixture)
{
    private readonly TestData data = new(fixture);
    private IServiceOrderService Orders => fixture.Get<IServiceOrderService>();
    private IPartService Parts => fixture.Get<IPartService>();

    private async Task<ServiceOrderDetailsDto> CreateOrderAsync()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var vehicle = await data.CreateVehicleAsync(customer.Id);
        var result = await Orders.CreateAsync(
            new CreateServiceOrderRequest(customer.Id, vehicle.Id, "Скрип при торможении", DateOnly.FromDateTime(DateTime.Today)),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value!;
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsOrderInCreatedStatus()
    {
        var order = await CreateOrderAsync();

        Assert.True(order.Number > 0);
        Assert.Equal("Created", order.Order.Status);
        Assert.Equal(0m, order.Order.TotalCost);
    }

    [Fact]
    public async Task Create_VehicleOfAnotherCustomer_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var owner = await data.CreateCustomerAsync();
        var stranger = await data.CreateCustomerAsync();
        var vehicle = await data.CreateVehicleAsync(owner.Id);

        var result = await Orders.CreateAsync(
            new CreateServiceOrderRequest(stranger.Id, vehicle.Id, "Диагностика", DateOnly.FromDateTime(DateTime.Today)),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.VehicleOwnerMismatch, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task AddPart_DecreasesStockAndCountsTotal()
    {
        var order = await CreateOrderAsync();
        var part = await data.CreatePartAsync(stock: 10, price: 620m);

        var work = await Orders.AddWorkAsync(order.Order.Id, new AddWorkItemRequest("Замена колодок", null, 2200m), CancellationToken.None);
        var withPart = await Orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 3), CancellationToken.None);

        Assert.True(work.IsSuccess);
        Assert.True(withPart.IsSuccess);
        Assert.Equal(2200m, withPart.Value!.Order.WorkTotal);
        Assert.Equal(1860m, withPart.Value.Order.PartsTotal);
        Assert.Equal(4060m, withPart.Value.Order.TotalCost);

        var stock = (await Parts.ListAsync(part.Article, false, CancellationToken.None)).Single().Stock;
        Assert.Equal(7, stock);
    }

    [Fact]
    public async Task AddPart_MoreThanInStock_IsRejectedAndStockIsKept()
    {
        var order = await CreateOrderAsync();
        var part = await data.CreatePartAsync(stock: 2);

        var result = await Orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 5), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotEnoughStock, result.Error!.ErrorCode);
        Assert.Equal(2, (await Parts.ListAsync(part.Article, false, CancellationToken.None)).Single().Stock);
    }

    [Fact]
    public async Task RemovePart_ReturnsStock()
    {
        var order = await CreateOrderAsync();
        var part = await data.CreatePartAsync(stock: 4);
        var added = await Orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 2), CancellationToken.None);

        var removed = await Orders.RemovePartAsync(order.Order.Id, added.Value!.Parts.Single().Id, CancellationToken.None);

        Assert.True(removed.IsSuccess);
        Assert.Empty(removed.Value!.Parts);
        Assert.Equal(4, (await Parts.ListAsync(part.Article, false, CancellationToken.None)).Single().Stock);
    }

    [Fact]
    public async Task Complete_WithoutWorks_IsRejected()
    {
        var order = await CreateOrderAsync();
        await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("InProgress"), CancellationToken.None);

        var result = await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("Completed"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task ChangeStatus_SkippingStep_IsRejected()
    {
        var order = await CreateOrderAsync();

        var result = await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("Issued"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.InvalidTransition, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task FullLifecycle_ClosesOrderAndBlocksChanges()
    {
        var order = await CreateOrderAsync();
        await Orders.AddWorkAsync(order.Order.Id, new AddWorkItemRequest("Диагностика", null, 1800m), CancellationToken.None);

        foreach (var status in new[] { "InProgress", "Completed", "Issued" })
        {
            var step = await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest(status), CancellationToken.None);
            Assert.True(step.IsSuccess, step.Error?.Message);
        }

        var closed = await Orders.GetAsync(order.Order.Id, CancellationToken.None);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today), closed.Value!.ClosedAt);

        var late = await Orders.AddWorkAsync(order.Order.Id, new AddWorkItemRequest("Ещё работа", null, 100m), CancellationToken.None);
        Assert.False(late.IsSuccess);
        Assert.Equal(ErrorCodes.OrderClosed, late.Error!.ErrorCode);
    }

    [Fact]
    public async Task Completed_OrderCompositionIsLocked()
    {
        var order = await CreateOrderAsync();
        var work = await Orders.AddWorkAsync(order.Order.Id, new AddWorkItemRequest("Диагностика", null, 1800m), CancellationToken.None);
        await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("InProgress"), CancellationToken.None);
        await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("Completed"), CancellationToken.None);

        var removed = await Orders.RemoveWorkAsync(order.Order.Id, work.Value!.Works.Single().Id, CancellationToken.None);

        Assert.False(removed.IsSuccess);
        Assert.Equal(ErrorCodes.OrderLocked, removed.Error!.ErrorCode);
    }

    [Fact]
    public async Task Cancel_ReturnsReservedPartsOnceAndZeroesCost()
    {
        var order = await CreateOrderAsync();
        var part = await data.CreatePartAsync(stock: 6);
        await Orders.AddPartAsync(order.Order.Id, new AddPartToOrderRequest(part.Id, 4), CancellationToken.None);

        var cancelled = await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("Cancelled"), CancellationToken.None);

        Assert.True(cancelled.IsSuccess);
        Assert.Equal(0m, cancelled.Value!.Order.TotalCost);
        Assert.Empty(cancelled.Value.Parts);
        Assert.Equal(6, (await Parts.ListAsync(part.Article, false, CancellationToken.None)).Single().Stock);
    }

    [Fact]
    public async Task List_FiltersByStatus()
    {
        var order = await CreateOrderAsync();
        await Orders.ChangeStatusAsync(order.Order.Id, new ChangeOrderStatusRequest("Cancelled"), CancellationToken.None);

        var cancelled = await Orders.ListAsync(new OrderFilter(OrderStatus.Cancelled, null), CancellationToken.None);
        var created = await Orders.ListAsync(new OrderFilter(OrderStatus.Created, null), CancellationToken.None);

        Assert.Contains(cancelled, o => o.Id == order.Order.Id);
        Assert.DoesNotContain(created, o => o.Id == order.Order.Id);
    }
}
