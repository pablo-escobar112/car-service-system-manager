using System.Net.Http;
using CarService.Contracts;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Orders;
using CarService.Modules.Parts;
using CarService.Modules.Reports;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;

namespace CarService.App.Infrastructure.Server;

// Реализации интерфейсов модулей для настольного приложения: каждый вызов уходит на сервер по HTTP.
// ViewModel работают с теми же интерфейсами, что и раньше, но бизнес-логика и база данных — на сервере.

public sealed class RemoteAuthService(ServerClient server, ISessionContext session) : IAuthService
{
    public async Task<bool> HasUsersAsync(CancellationToken cancellationToken) =>
        (await server.GetAsync<SetupStatusDto>("api/setup/status", cancellationToken)).HasUsers;

    public async Task<OperationResult<UserDto>> RegisterFirstAdministratorAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var created = await server.SendAsync<UserDto>(HttpMethod.Post, "api/setup/admin", request, cancellationToken);
        if (!created.IsSuccess)
            return created;
        return await LoginAsync(new LoginRequest(request.Login, request.Password), cancellationToken);
    }

    public async Task<OperationResult<UserDto>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await server.SendAsync<LoginResponseDto>(HttpMethod.Post, "api/auth/login", request, cancellationToken);
        if (!result.IsSuccess || result.Value is null)
            return OperationResult<UserDto>.Fail(result.Error?.ErrorCode ?? ErrorCodes.Unauthorized, result.Error?.Message ?? "Не удалось войти.");
        server.Token = result.Value.Token;
        session.SignIn(result.Value.User);
        return OperationResult<UserDto>.Ok(result.Value.User);
    }

    public void Logout()
    {
        var token = server.Token;
        server.Token = null;
        session.SignOut();
        if (!string.IsNullOrEmpty(token))
            _ = server.LogoutAsync(token);
    }
}

public sealed class RemoteUserService(ServerClient server) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken) =>
        await server.GetAsync<UserDto[]>("api/users", cancellationToken);

    public Task<OperationResult<UserDto>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<UserDto>(HttpMethod.Post, "api/users", request, cancellationToken);

    public Task<OperationResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken) =>
        server.SendAsync(HttpMethod.Post, $"api/users/{userId}/active", new SetActiveRequest(isActive), cancellationToken);
}

public sealed class RemoteCustomerService(ServerClient server) : ICustomerService
{
    public async Task<IReadOnlyList<CustomerListItemDto>> ListAsync(string? search, CancellationToken cancellationToken) =>
        await server.GetAsync<CustomerListItemDto[]>("api/customers" + ServerClient.Query(("search", search)), cancellationToken);

    public Task<OperationResult<CustomerDto>> CreateAsync(SaveCustomerRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<CustomerDto>(HttpMethod.Post, "api/customers", request, cancellationToken);

    public Task<OperationResult<CustomerDto>> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<CustomerDto>(HttpMethod.Put, $"api/customers/{id}", request, cancellationToken);

    public Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        server.SendAsync(HttpMethod.Delete, $"api/customers/{id}", null, cancellationToken);
}

public sealed class RemoteVehicleService(ServerClient server) : IVehicleService
{
    public async Task<IReadOnlyList<VehicleListItemDto>> ListAsync(Guid? customerId, string? search, CancellationToken cancellationToken) =>
        await server.GetAsync<VehicleListItemDto[]>("api/vehicles" + ServerClient.Query(("customerId", customerId), ("search", search)), cancellationToken);

    public Task<OperationResult<VehicleDto>> CreateAsync(SaveVehicleRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<VehicleDto>(HttpMethod.Post, "api/vehicles", request, cancellationToken);

    public Task<OperationResult<VehicleDto>> UpdateAsync(Guid id, SaveVehicleRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<VehicleDto>(HttpMethod.Put, $"api/vehicles/{id}", request, cancellationToken);

    public Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        server.SendAsync(HttpMethod.Delete, $"api/vehicles/{id}", null, cancellationToken);
}

public sealed class RemotePartService(ServerClient server) : IPartService
{
    public async Task<IReadOnlyList<PartDto>> ListAsync(string? search, bool onlyLowStock, CancellationToken cancellationToken) =>
        await server.GetAsync<PartDto[]>("api/parts" + ServerClient.Query(("search", search), ("lowStock", onlyLowStock)), cancellationToken);

    public Task<OperationResult<PartDto>> CreateAsync(SavePartRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<PartDto>(HttpMethod.Post, "api/parts", request, cancellationToken);

    public Task<OperationResult<PartDto>> UpdateAsync(Guid id, SavePartRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<PartDto>(HttpMethod.Put, $"api/parts/{id}", request, cancellationToken);

    public Task<OperationResult<PartDto>> ReceiveAsync(Guid id, StockReceiptRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<PartDto>(HttpMethod.Post, $"api/parts/{id}/receive", request, cancellationToken);

    public Task<OperationResult<PartDto>> AdjustStockAsync(Guid id, StockAdjustmentRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<PartDto>(HttpMethod.Post, $"api/parts/{id}/adjust", request, cancellationToken);

    public Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        server.SendAsync(HttpMethod.Delete, $"api/parts/{id}", null, cancellationToken);
}

public sealed class RemoteServiceOrderService(ServerClient server) : IServiceOrderService
{
    public async Task<IReadOnlyList<ServiceOrderListItemDto>> ListAsync(OrderFilter filter, CancellationToken cancellationToken) =>
        await server.GetAsync<ServiceOrderListItemDto[]>("api/orders" + ServerClient.Query(("status", filter.Status?.ToString()), ("search", filter.Search)), cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Get, $"api/orders/{id}", null, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> CreateAsync(CreateServiceOrderRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Post, "api/orders", request, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> ChangeStatusAsync(Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Post, $"api/orders/{id}/status", request, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> AddWorkAsync(Guid id, AddWorkItemRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Post, $"api/orders/{id}/works", request, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> UpdateWorkAsync(Guid id, Guid workId, AddWorkItemRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Put, $"api/orders/{id}/works/{workId}", request, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> RemoveWorkAsync(Guid id, Guid workId, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Delete, $"api/orders/{id}/works/{workId}", null, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> AddPartAsync(Guid id, AddPartToOrderRequest request, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Post, $"api/orders/{id}/parts", request, cancellationToken);

    public Task<OperationResult<ServiceOrderDetailsDto>> RemovePartAsync(Guid id, Guid orderPartId, CancellationToken cancellationToken) =>
        server.SendAsync<ServiceOrderDetailsDto>(HttpMethod.Delete, $"api/orders/{id}/parts/{orderPartId}", null, cancellationToken);
}

public sealed class RemoteDashboardService(ServerClient server) : IDashboardService
{
    public Task<DashboardDto> GetAsync(DateOnly today, CancellationToken cancellationToken) =>
        server.GetAsync<DashboardDto>("api/dashboard" + ServerClient.Query(("today", today)), cancellationToken);
}
