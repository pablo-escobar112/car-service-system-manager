using CarService.Contracts;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Parts;
using CarService.Modules.Reports;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;

namespace CarService.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class AccessAndStockTests(DatabaseFixture fixture)
{
    private readonly TestData data = new(fixture);

    [Fact]
    public async Task WithoutSignIn_ModulesRejectOperations()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();
        var part = await data.CreatePartAsync(5);
        fixture.Get<ISessionContext>().SignOut();

        var createCustomer = await fixture.Get<ICustomerService>().CreateAsync(
            new SaveCustomerRequest("Клиент Тестов", "+7 905 111-22-33", null), CancellationToken.None);
        var createVehicle = await fixture.Get<IVehicleService>().CreateAsync(
            new SaveVehicleRequest(customer.Id, "Kia", "Rio", "А123ВС77", 2020), CancellationToken.None);
        var receive = await fixture.Get<IPartService>().ReceiveAsync(part.Id, new StockReceiptRequest(1), CancellationToken.None);
        var customers = await fixture.Get<ICustomerService>().ListAsync(null, CancellationToken.None);
        var parts = await fixture.Get<IPartService>().ListAsync(null, false, CancellationToken.None);
        var dashboard = await fixture.Get<IDashboardService>().GetAsync(DateOnly.FromDateTime(DateTime.Today), CancellationToken.None);

        Assert.Equal(ErrorCodes.Unauthorized, createCustomer.Error!.ErrorCode);
        Assert.Equal(ErrorCodes.Unauthorized, createVehicle.Error!.ErrorCode);
        Assert.Equal(ErrorCodes.Unauthorized, receive.Error!.ErrorCode);
        Assert.Empty(customers);
        Assert.Empty(parts);
        Assert.Empty(dashboard.Months);
    }

    [Fact]
    public async Task UserList_IsAvailableOnlyToAdministrator()
    {
        await data.SignInAsync(UserRole.Manager);
        var asManager = await fixture.Get<IUserService>().ListAsync(CancellationToken.None);

        await data.SignInAsync(UserRole.Administrator);
        var asAdministrator = await fixture.Get<IUserService>().ListAsync(CancellationToken.None);

        Assert.Empty(asManager);
        Assert.NotEmpty(asAdministrator);
    }

    [Fact]
    public async Task Customer_PhoneIsStoredInSingleFormat()
    {
        await data.SignInAsync(UserRole.Manager);

        var result = await fixture.Get<ICustomerService>().CreateAsync(
            new SaveCustomerRequest("Пётр Иванов-Сидоров", "8 (905) 111-22-33", null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("+79051112233", result.Value!.Phone);
    }

    [Theory]
    [InlineData("Иван", "+7 905 111-22-33")]
    [InlineData("Иван 123", "+7 905 111-22-33")]
    [InlineData("Иван Петров", "12345")]
    [InlineData("Иван Петров", "+7 905 abc-22-33")]
    public async Task Customer_InvalidNameOrPhone_IsRejected(string name, string phone)
    {
        await data.SignInAsync(UserRole.Manager);

        var result = await fixture.Get<ICustomerService>().CreateAsync(new SaveCustomerRequest(name, phone, null), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task Customer_SearchByPhoneDigits_FindsCustomer()
    {
        await data.SignInAsync(UserRole.Manager);
        var created = await fixture.Get<ICustomerService>().CreateAsync(
            new SaveCustomerRequest("Поисков Телефон", "+7 (916) 555-44-33", null), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);

        var found = await fixture.Get<ICustomerService>().ListAsync("916-555", CancellationToken.None);

        Assert.Contains(found, c => c.Id == created.Value!.Id);
    }

    [Fact]
    public async Task Vehicle_InvalidPlate_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var customer = await data.CreateCustomerAsync();

        var result = await fixture.Get<IVehicleService>().CreateAsync(
            new SaveVehicleRequest(customer.Id, "Kia", "Rio", "123", 2020), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task Stock_Receipt_IncreasesStock()
    {
        await data.SignInAsync(UserRole.Manager);
        var part = await data.CreatePartAsync(5);

        var result = await fixture.Get<IPartService>().ReceiveAsync(part.Id, new StockReceiptRequest(7), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(12, result.Value!.Stock);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task Stock_Receipt_WithNonPositiveQuantity_IsRejected(int quantity)
    {
        await data.SignInAsync(UserRole.Manager);
        var part = await data.CreatePartAsync(5);

        var result = await fixture.Get<IPartService>().ReceiveAsync(part.Id, new StockReceiptRequest(quantity), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task Stock_Adjustment_WithStaleExpectedStock_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var part = await data.CreatePartAsync(5);
        var parts = fixture.Get<IPartService>();
        await parts.ReceiveAsync(part.Id, new StockReceiptRequest(10), CancellationToken.None);

        var stale = await parts.AdjustStockAsync(part.Id, new StockAdjustmentRequest(5, 1), CancellationToken.None);
        var actual = await parts.AdjustStockAsync(part.Id, new StockAdjustmentRequest(15, 3), CancellationToken.None);

        Assert.False(stale.IsSuccess);
        Assert.Equal(ErrorCodes.Conflict, stale.Error!.ErrorCode);
        Assert.True(actual.IsSuccess, actual.Error?.Message);
        Assert.Equal(3, actual.Value!.Stock);
    }

    [Fact]
    public async Task Stock_Adjustment_ToNegativeValue_IsRejected()
    {
        await data.SignInAsync(UserRole.Manager);
        var part = await data.CreatePartAsync(5);

        var result = await fixture.Get<IPartService>().AdjustStockAsync(part.Id, new StockAdjustmentRequest(5, -1), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error!.ErrorCode);
    }

    [Fact]
    public async Task PartCardEdit_DoesNotChangeStock()
    {
        await data.SignInAsync(UserRole.Manager);
        var part = await data.CreatePartAsync(5);

        var result = await fixture.Get<IPartService>().UpdateAsync(
            part.Id, new SavePartRequest(part.Article, "Новое название", 650m, 999, 2), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(5, result.Value!.Stock);
        Assert.Equal("Новое название", result.Value.Name);
    }
}
