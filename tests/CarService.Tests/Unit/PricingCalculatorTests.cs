using CarService.Modules.Pricing;

namespace CarService.Tests.Unit;

public class PricingCalculatorTests
{
    [Fact]
    public void Calculate_SumsWorksAndParts()
    {
        var totals = PricingCalculator.Calculate([1500m, 2200m], [(2, 620m), (1, 3450m)]);

        Assert.Equal(3700m, totals.WorkTotal);
        Assert.Equal(4690m, totals.PartsTotal);
        Assert.Equal(8390m, totals.Total);
    }

    [Fact]
    public void Calculate_EmptyOrder_ReturnsZero()
    {
        var totals = PricingCalculator.Calculate([], []);

        Assert.Equal(0m, totals.Total);
    }

    [Fact]
    public void LineTotal_RoundsToKopecks()
    {
        Assert.Equal(10.02m, PricingCalculator.LineTotal(3, 3.340m));
        Assert.Equal(0.04m, PricingCalculator.LineTotal(1, 0.035m));
    }
}
