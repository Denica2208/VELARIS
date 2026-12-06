using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly VelarisDbContext _context;

    public IndexModel(VelarisDbContext context)
    {
        _context = context;
    }

    public int TotalProducts { get; set; }
    public int TotalOrders { get; set; }
    public int PaidOrFulfilledOrders { get; set; }
    public decimal TotalRevenue { get; set; }
    public int ActiveCoupons { get; set; }
    public List<Product> LowStockProducts { get; set; } = new();
    public List<Order> RecentOrders { get; set; } = new();

    public async Task OnGetAsync()
    {
        TotalProducts = await _context.Products.CountAsync();
        TotalOrders = await _context.Orders.CountAsync();

        var revenueOrders = await _context.Orders
            .Where(o => o.Status == "Paid" || o.Status == "Shipped" || o.Status == "Delivered")
            .ToListAsync();

        PaidOrFulfilledOrders = revenueOrders.Count;
        TotalRevenue = revenueOrders.Sum(o => o.TotalAmount);

        ActiveCoupons = await _context.PromoCodes
            .CountAsync(c => c.IsActive && (!c.ExpiresAt.HasValue || c.ExpiresAt.Value > DateTime.UtcNow));

        LowStockProducts = await _context.Products
            .Include(p => p.Category)
            .Where(p => p.StockLevel <= 10)
            .OrderBy(p => p.StockLevel)
            .Take(8)
            .ToListAsync();

        RecentOrders = await _context.Orders
            .OrderByDescending(o => o.CreatedAt)
            .Take(6)
            .ToListAsync();
    }
}
