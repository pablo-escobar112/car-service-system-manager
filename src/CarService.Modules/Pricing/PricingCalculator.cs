namespace CarService.Modules.Pricing;

public readonly record struct OrderTotals(decimal WorkTotal, decimal PartsTotal)
{
    public decimal Total => WorkTotal + PartsTotal;
}

public static class PricingCalculator
{
    public static decimal LineTotal(int quantity, decimal unitPrice) =>
        decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

    public static OrderTotals Calculate(IEnumerable<decimal> workPrices, IEnumerable<(int Quantity, decimal UnitPrice)> parts)
    {
        var work = workPrices.Sum(price => decimal.Round(price, 2, MidpointRounding.AwayFromZero));
        var partsTotal = parts.Sum(p => LineTotal(p.Quantity, p.UnitPrice));
        return new OrderTotals(work, partsTotal);
    }
}
