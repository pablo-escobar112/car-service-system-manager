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

/// <summary>
/// Сведения о запчасти. Поле Stock учитывается только при создании (начальный остаток),
/// при редактировании карточки остаток меняют отдельные операции поступления и корректировки.
/// </summary>
public sealed record SavePartRequest(
    string Article,
    string Name,
    decimal Price,
    int Stock,
    int MinStock);

/// <summary>Поступление запчастей на склад.</summary>
public sealed record StockReceiptRequest(int Quantity);

/// <summary>
/// Корректировка остатка: ExpectedStock — остаток, который видел пользователь, NewStock — фактическое количество.
/// Если остаток на складе уже изменился, операция отклоняется.
/// </summary>
public sealed record StockAdjustmentRequest(int ExpectedStock, int NewStock);

public sealed record OrderFilter(OrderStatus? Status, string? Search);
