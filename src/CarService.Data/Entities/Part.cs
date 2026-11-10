namespace CarService.Data.Entities;

public class Part
{
    public Guid Id { get; set; }
    public string Article { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int MinStock { get; set; }
    public uint Version { get; set; }
}
