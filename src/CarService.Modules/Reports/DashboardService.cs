using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using CarService.Modules.Orders;
using Microsoft.EntityFrameworkCore;

namespace CarService.Modules.Reports;

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(DateOnly today, CancellationToken cancellationToken);
}

public sealed class DashboardService(IDbContextFactory<CarServiceDbContext> factory, ISessionContext session) : IDashboardService
{
    private const int MonthsInChart = 6;
    private const int RecentOrdersCount = 6;

    public async Task<DashboardDto> GetAsync(DateOnly today, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return new DashboardDto(
                0,
                0,
                0,
                0,
                0,
                new List<MonthRevenueDto>(),
                new List<ServiceOrder>().Select(OrderMapper.ToListItem).ToList());
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var chartStart = thisMonth.AddMonths(-(MonthsInChart - 1));

        var active = await db.Orders.CountAsync(
            o => o.Status == OrderStatus.Created || o.Status == OrderStatus.InProgress, cancellationToken);

        var lowStock = await db.Parts.CountAsync(p => p.Stock <= p.MinStock, cancellationToken);

        var issued = await db.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Vehicle)
            .Include(o => o.Works)
            .Include(o => o.Parts)
            .Where(o => o.Status == OrderStatus.Issued && o.ClosedAt >= chartStart)
            .ToListAsync(cancellationToken);

        var byMonth = issued
            .GroupBy(o => new DateOnly(o.ClosedAt!.Value.Year, o.ClosedAt.Value.Month, 1))
            .ToDictionary(g => g.Key, g => g.Sum(OrderMapper.TotalCost));

        var months = Enumerable.Range(0, MonthsInChart)
            .Select(i => chartStart.AddMonths(i))
            .Select(m => new MonthRevenueDto(m, byMonth.GetValueOrDefault(m)))
            .ToList();

        var closedThisMonth = issued.Count(o => o.ClosedAt >= thisMonth);

        var recentEntities = await db.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Vehicle)
            .Include(o => o.Works)
            .Include(o => o.Parts)
            .OrderByDescending(o => o.Number)
            .Take(RecentOrdersCount)
            .ToListAsync(cancellationToken);

        return new DashboardDto(
            active,
            closedThisMonth,
            months[^1].Amount,
            months[^2].Amount,
            lowStock,
            months,
            recentEntities.Select(OrderMapper.ToListItem).ToList());
    }
}
