namespace CarService.Data.Entities;

public class WorkItem
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public ServiceOrder Order { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
}
