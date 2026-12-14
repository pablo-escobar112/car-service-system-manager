using CarService.Contracts;

namespace CarService.Data.Entities;

public class ServiceOrder
{
    public Guid Id { get; set; }
    public int Number { get; set; }
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public Guid VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public Guid? CreatedByUserId { get; set; }
    public string ProblemDescription { get; set; } = string.Empty;
    public OrderStatus Status { get; set; } = OrderStatus.Created;
    public DateOnly CreatedAt { get; set; }
    public DateOnly? ClosedAt { get; set; }
    public uint Version { get; set; }
    public List<WorkItem> Works { get; set; } = [];
    public List<OrderPart> Parts { get; set; } = [];
}
