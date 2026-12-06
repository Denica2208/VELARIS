using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;
using Velaris.Store.Services;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class OrdersModel : PageModel
{
    private readonly VelarisDbContext _context;
    private readonly OrderWorkflowService _workflowService;

    public OrdersModel(VelarisDbContext context, OrderWorkflowService workflowService)
    {
        _context = context;
        _workflowService = workflowService;
    }

    public List<Order> Orders { get; set; } = new();
    public string? StatusFilter { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();

    [TempData]
    public string? SuccessMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync(string? status)
    {
        StatusFilter = status;

        var allStatuses = await _context.Orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        StatusCounts = allStatuses.ToDictionary(x => x.Status, x => x.Count);
        StatusCounts["All"] = allStatuses.Sum(x => x.Count);

        var query = _context.Orders
            .Include(o => o.Items)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(o => o.Status == status);
        }

        Orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostTransitionAsync(int orderId, string targetStatus, string? currentFilter)
    {
        var (success, message) = await _workflowService.TransitionStatusAsync(orderId, targetStatus);
        if (success) SuccessMessage = message;
        else ErrorMessage = message;

        return RedirectToPage(new { status = currentFilter });
    }
}
