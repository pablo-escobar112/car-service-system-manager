namespace CarService.Data.Entities;

public class Customer
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public List<Vehicle> Vehicles { get; set; } = [];
    public List<ServiceOrder> Orders { get; set; } = [];
}
