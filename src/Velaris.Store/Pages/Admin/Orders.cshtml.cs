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

    [TempData]
    public string? SuccessMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync()
    {
        Orders = await _context.Orders
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostTransitionAsync(int orderId, string targetStatus)
    {
        var (success, message) = await _workflowService.TransitionStatusAsync(orderId, targetStatus);
        if (success) SuccessMessage = message;
        else ErrorMessage = message;

        return RedirectToPage();
    }
}
