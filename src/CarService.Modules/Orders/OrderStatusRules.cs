using CarService.Contracts;

namespace CarService.Modules.Orders;

public static class OrderStatusRules
{
    /// <summary>Закрытый заказ (выдан или отменён): никакие изменения недопустимы.</summary>
    public static bool IsClosed(OrderStatus status) =>
        status is OrderStatus.Issued or OrderStatus.Cancelled;

    /// <summary>Состав заказа (работы и запчасти) можно менять только в статусах «Создан» и «В работе».</summary>
    public static bool IsEditable(OrderStatus status) =>
        status is OrderStatus.Created or OrderStatus.InProgress;

    public static bool CanChange(OrderStatus from, OrderStatus to) => (from, to) switch
    {
        (OrderStatus.Created, OrderStatus.InProgress) => true,
        (OrderStatus.Created, OrderStatus.Cancelled) => true,
        (OrderStatus.InProgress, OrderStatus.Completed) => true,
        (OrderStatus.InProgress, OrderStatus.Cancelled) => true,
        (OrderStatus.Completed, OrderStatus.Issued) => true,
        _ => false
    };

    public static IReadOnlyList<OrderStatus> NextStatuses(OrderStatus from) =>
        Enum.GetValues<OrderStatus>().Where(to => CanChange(from, to)).ToList();
}
