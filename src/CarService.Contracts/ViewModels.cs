namespace CarService.Contracts;

public sealed record UserDto(
    Guid Id,
    string Login,
    string FullName,
    UserRole Role,
    bool IsActive);

public sealed record CustomerListItemDto(
    Guid Id,
    string FullName,
    string Phone,
    string? Email,
    int VehicleCount,
    int OrderCount);

public sealed record VehicleListItemDto(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string Make,
    string Model,
    string RegistrationNumber,
    int? Year);

public sealed record PartDto(
    Guid Id,
    string Article,
    string Name,
    decimal Price,
    int Stock,
    int MinStock);

public sealed record ServiceOrderListItemDto(
    Guid Id,
    int Number,
    string CustomerName,
    string VehicleTitle,
    OrderStatus Status,
    DateOnly CreatedAt,
    decimal TotalCost);

public sealed record ServiceOrderDetailsDto(
    ServiceOrderDto Order,
    int Number,
    string CustomerName,
    string CustomerPhone,
    string VehicleTitle,
    DateOnly CreatedAt,
    DateOnly? ClosedAt,
    IReadOnlyList<WorkItemDto> Works,
    IReadOnlyList<OrderPartDto> Parts);

public sealed record MonthRevenueDto(DateOnly Month, decimal Amount);

public sealed record DashboardDto(
    int ActiveOrders,
    int ClosedThisMonth,
    decimal RevenueThisMonth,
    decimal RevenuePreviousMonth,
    int LowStockParts,
    IReadOnlyList<MonthRevenueDto> Months,
    IReadOnlyList<ServiceOrderListItemDto> RecentOrders);
