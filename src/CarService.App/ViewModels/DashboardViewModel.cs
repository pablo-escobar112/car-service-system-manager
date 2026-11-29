using CarService.App.Infrastructure;
using CarService.Contracts;
using CarService.Modules.Reports;

namespace CarService.App.ViewModels;

public sealed record MonthBar(string Label, string ValueText, double Height, bool IsCurrent);

public sealed class DashboardViewModel(IDashboardService service) : PageViewModel
{
    private const double ChartHeight = 220;

    private int activeOrders;
    private int closedThisMonth;
    private string revenueText = Formatting.Money(0);
    private string revenueComparison = string.Empty;
    private int lowStockParts;
    private IReadOnlyList<MonthBar> bars = [];
    private IReadOnlyList<ServiceOrderListItemDto> recentOrders = [];
    private string period = Formatting.MonthFull(DateOnly.FromDateTime(DateTime.Today));

    public override string Title => "Обзор";

    public string Period
    {
        get => period;
        private set => SetProperty(ref period, value);
    }

    public int ActiveOrders
    {
        get => activeOrders;
        private set => SetProperty(ref activeOrders, value);
    }

    public int ClosedThisMonth
    {
        get => closedThisMonth;
        private set => SetProperty(ref closedThisMonth, value);
    }

    public string RevenueText
    {
        get => revenueText;
        private set => SetProperty(ref revenueText, value);
    }

    public string RevenueComparison
    {
        get => revenueComparison;
        private set => SetProperty(ref revenueComparison, value);
    }

    public int LowStockParts
    {
        get => lowStockParts;
        private set => SetProperty(ref lowStockParts, value);
    }

    public IReadOnlyList<MonthBar> Bars
    {
        get => bars;
        private set => SetProperty(ref bars, value);
    }

    public IReadOnlyList<ServiceOrderListItemDto> RecentOrders
    {
        get => recentOrders;
        private set => SetProperty(ref recentOrders, value);
    }

    public override Task LoadAsync() => RunAsync(async () =>
    {
        IsLoading = true;
        try
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var data = await service.GetAsync(today, Token);

            Period = Formatting.MonthFull(today);
            ActiveOrders = data.ActiveOrders;
            ClosedThisMonth = data.ClosedThisMonth;
            LowStockParts = data.LowStockParts;
            RevenueText = Formatting.Money(data.RevenueThisMonth);
            RevenueComparison = Compare(data.RevenueThisMonth, data.RevenuePreviousMonth);
            RecentOrders = data.RecentOrders;

            var max = data.Months.Max(m => m.Amount);
            Bars = data.Months
                .Select((m, i) => new MonthBar(
                    Formatting.MonthShort(m.Month),
                    Formatting.Money(m.Amount),
                    max <= 0 ? 4 : Math.Max(4, (double)(m.Amount / max) * ChartHeight),
                    i == data.Months.Count - 1))
                .ToList();
        }
        finally
        {
            IsLoading = false;
        }
    });

    private static string Compare(decimal current, decimal previous)
    {
        if (previous <= 0)
        {
            return "в прошлом месяце выручки не было";
        }

        var change = (current - previous) / previous * 100;
        var sign = change >= 0 ? "+" : "−";
        return $"{sign}{Math.Abs(change):0}% к прошлому месяцу";
    }
}
