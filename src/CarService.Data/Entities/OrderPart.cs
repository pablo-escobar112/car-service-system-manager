namespace CarService.Data.Entities;

public class OrderPart
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public ServiceOrder Order { get; set; } = null!;
    public Guid PartId { get; set; }
    public Part Part { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
