using CarService.Contracts;
using CarService.Data.Entities;
using CarService.Modules.Pricing;

namespace CarService.Modules.Orders;

internal static class OrderMapper
{
    public static string VehicleTitle(Vehicle vehicle) =>
        $"{vehicle.Make} {vehicle.Model}, {vehicle.RegistrationNumber}";

    /// <summary>Стоимость отменённого заказа равна нулю: работы не оплачиваются, запчасти возвращены на склад.</summary>
    private static (decimal WorkTotal, decimal PartsTotal, decimal Total) Totals(ServiceOrder order)
    {
        var cancelled = order.Status == OrderStatus.Cancelled;
        var works = cancelled ? Enumerable.Empty<decimal>() : order.Works.Select(w => w.Price);
        var parts = cancelled ? Enumerable.Empty<(int Quantity, decimal UnitPrice)>() : order.Parts.Select(p => (p.Quantity, p.UnitPrice));
        var totals = PricingCalculator.Calculate(works, parts);
        return (totals.WorkTotal, totals.PartsTotal, totals.Total);
    }

    public static decimal TotalCost(ServiceOrder order) => Totals(order).Total;

    public static ServiceOrderListItemDto ToListItem(ServiceOrder order) =>
        new(order.Id, order.Number, order.Customer.FullName, VehicleTitle(order.Vehicle), order.Status, order.CreatedAt, TotalCost(order));

    public static ServiceOrderDetailsDto ToDetails(ServiceOrder order)
    {
        var totals = Totals(order);

        var header = new ServiceOrderDto(
            order.Id,
            order.CustomerId,
            order.VehicleId,
            order.ProblemDescription,
            order.Status.ToString(),
            totals.WorkTotal,
            totals.PartsTotal,
            totals.Total);

        var works = order.Works
            .Select(w => new WorkItemDto(w.Id, w.OrderId, w.Name, w.Description, w.Price))
            .ToList();

        var parts = order.Parts
            .Select(p => new OrderPartDto(p.Id, p.OrderId, p.PartId, p.Part.Name, p.Quantity, p.UnitPrice, PricingCalculator.LineTotal(p.Quantity, p.UnitPrice)))
            .ToList();

        return new ServiceOrderDetailsDto(
            header,
            order.Number,
            order.Customer.FullName,
            order.Customer.Phone,
            VehicleTitle(order.Vehicle),
            order.CreatedAt,
            order.ClosedAt,
            works,
            parts);
    }
}
