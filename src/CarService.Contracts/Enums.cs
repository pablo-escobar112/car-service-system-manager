namespace CarService.Contracts;

public enum UserRole
{
    Administrator = 1,
    Manager = 2
}

public enum OrderStatus
{
    Created = 1,
    InProgress = 2,
    Completed = 3,
    Issued = 4,
    Cancelled = 5
}
