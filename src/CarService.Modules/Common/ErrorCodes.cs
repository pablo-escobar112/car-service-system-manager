namespace CarService.Modules.Common;

public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string Forbidden = "forbidden";
    public const string Unauthorized = "unauthorized";
    public const string InvalidCredentials = "invalid_credentials";
    public const string OrderClosed = "order_closed";
    public const string OrderLocked = "order_locked";
    public const string InvalidTransition = "invalid_status_transition";
    public const string NotEnoughStock = "not_enough_stock";
    public const string VehicleOwnerMismatch = "vehicle_owner_mismatch";
    public const string HasDependencies = "has_dependencies";
}
