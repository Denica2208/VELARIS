using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;

namespace Velaris.Store.Services;

public record DailySalesPoint(string DateLabel, decimal Revenue, int OrderCount);
public record TopProductSales(string SKU, string ProductName, int UnitsSold, decimal Revenue);
public record SalesReportDto(
    DateTime StartDate,
    DateTime EndDate,
    decimal TotalRevenue,
    int OrderCount,
    decimal AverageOrderValue,
    List<DailySalesPoint> DailySeries,
    List<TopProductSales> TopProducts);

/// <summary>
/// Sales analytics service computing daily revenue chart, Top 5 products, and Average Order Value (B4 Bonus).
/// </summary>
public class SalesAnalyticsService
{
    private readonly VelarisDbContext _context;
    private static readonly string[] RevenueStatuses = { "Paid", "Shipped", "Delivered" };

    public SalesAnalyticsService(VelarisDbContext context)
    {
        _context = context;
    }

    public async Task<SalesReportDto> GetSalesReportAsync(DateTime startDate, DateTime endDate)
    {
        var startUtc = startDate.Date;
        var endExclusiveUtc = endDate.Date.AddDays(1);

        var orders = await _context.Orders
            .Include(o => o.Items)
            .AsNoTracking()
            .Where(o => RevenueStatuses.Contains(o.Status) &&
                        o.CreatedAt >= startUtc &&
                        o.CreatedAt < endExclusiveUtc)
            .ToListAsync();

        decimal totalRevenue = orders.Sum(o => o.TotalAmount);
        int orderCount = orders.Count;
        decimal aov = orderCount > 0 ? Math.Round(totalRevenue / orderCount, 2) : 0m;

        // Build complete daily time series across the selected interval
        var byDate = orders
            .GroupBy(o => o.CreatedAt.Date)
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(x => x.TotalAmount), Count: g.Count()));

        var dailySeries = new List<DailySalesPoint>();
        int spanDays = Math.Clamp((endDate.Date - startUtc).Days + 1, 1, 90);
        for (int i = 0; i < spanDays; i++)
        {
            var day = startUtc.AddDays(i);
            byDate.TryGetValue(day, out var metrics);
            dailySeries.Add(new DailySalesPoint(day.ToString("dd MMM"), metrics.Revenue, metrics.Count));
        }

        // Top 5 products by revenue & units sold in the interval
        var topProducts = orders
            .SelectMany(o => o.Items)
            .GroupBy(i => new { i.SKU, i.ProductName })
            .Select(g => new TopProductSales(
                g.Key.SKU,
                g.Key.ProductName,
                g.Sum(x => x.Quantity),
                g.Sum(x => x.UnitPrice * x.Quantity)))
            .OrderByDescending(x => x.Revenue)
            .ThenByDescending(x => x.UnitsSold)
            .Take(5)
            .ToList();

        return new SalesReportDto(startUtc, endDate.Date, totalRevenue, orderCount, aov, dailySeries, topProducts);
    }
}
