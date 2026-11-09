namespace CarService.Contracts;

public sealed record LoginRequest(string Login, string Password);

public sealed record CreateUserRequest(string Login, string FullName, string Password, UserRole Role);

public sealed record SaveCustomerRequest(string FullName, string Phone, string? Email);

public sealed record SaveVehicleRequest(
    Guid CustomerId,
    string Make,
    string Model,
    string RegistrationNumber,
    int? Year);

public sealed record SavePartRequest(
    string Article,
    string Name,
    decimal Price,
    int Stock,
    int MinStock);

public sealed record OrderFilter(OrderStatus? Status, string? Search);
