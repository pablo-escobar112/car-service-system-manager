using CarService.Contracts;
using CarService.Modules.Orders;

namespace CarService.Tests.Unit;

public class OrderStatusRulesTests
{
    [Theory]
    [InlineData(OrderStatus.Created, OrderStatus.InProgress)]
    [InlineData(OrderStatus.Created, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Completed)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Completed, OrderStatus.Issued)]
    public void CanChange_AllowedTransitions(OrderStatus from, OrderStatus to)
    {
        Assert.True(OrderStatusRules.CanChange(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Created, OrderStatus.Completed)]
    [InlineData(OrderStatus.Created, OrderStatus.Issued)]
    [InlineData(OrderStatus.Completed, OrderStatus.InProgress)]
    [InlineData(OrderStatus.Issued, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Created)]
    public void CanChange_ForbiddenTransitions(OrderStatus from, OrderStatus to)
    {
        Assert.False(OrderStatusRules.CanChange(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Issued, true)]
    [InlineData(OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Created, false)]
    [InlineData(OrderStatus.InProgress, false)]
    [InlineData(OrderStatus.Completed, false)]
    public void IsClosed_MatchesStatus(OrderStatus status, bool expected)
    {
        Assert.Equal(expected, OrderStatusRules.IsClosed(status));
    }
}
