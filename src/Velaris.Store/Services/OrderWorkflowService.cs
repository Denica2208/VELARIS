using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;

namespace Velaris.Store.Services;

/// <summary>
/// Enforces valid Order lifecycle state transitions for Admin Dashboard (A9).
/// </summary>
public class OrderWorkflowService
{
    private readonly VelarisDbContext _context;
    private readonly InventoryService _inventoryService;

    private static readonly Dictionary<string, string[]> AllowedTransitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["New"] = new[] { "Paid", "Cancelled" },
        ["Paid"] = new[] { "Shipped", "Cancelled" },
        ["Shipped"] = new[] { "Delivered" },
        ["Delivered"] = Array.Empty<string>(),
        ["Cancelled"] = Array.Empty<string>()
    };

    public OrderWorkflowService(VelarisDbContext context, InventoryService inventoryService)
    {
        _context = context;
        _inventoryService = inventoryService;
    }

    public static IReadOnlyList<string> GetAllowedNextStatuses(string currentStatus)
    {
        return AllowedTransitions.TryGetValue(currentStatus, out var next)
            ? next
            : Array.Empty<string>();
    }

    public async Task<(bool success, string message)> TransitionStatusAsync(int orderId, string targetStatus)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return (false, "Comanda nu a fost găsită.");
        }

        if (order.Status.Equals(targetStatus, StringComparison.OrdinalIgnoreCase))
        {
            return (false, $"Comanda {order.OrderNumber} are deja statusul «{order.Status}».");
        }

        var allowed = GetAllowedNextStatuses(order.Status);
        if (!allowed.Contains(targetStatus, StringComparer.OrdinalIgnoreCase))
        {
            return (false, $"Tranziție invalidă: nu poți schimba statusul din «{order.Status}» în «{targetStatus}».");
        }

        string previousStatus = order.Status;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // If admin manually marks a New order as Paid, deduct inventory atomically
            if (previousStatus == "New" && targetStatus == "Paid")
            {
                var (ok, msg) = await _inventoryService.DeductStockForOrderAsync(order.Id);
                if (!ok)
                {
                    await transaction.RollbackAsync();
                    return (false, msg);
                }
            }

            // If a previously Paid order is cancelled, restore inventory atomically
            if (previousStatus == "Paid" && targetStatus == "Cancelled")
            {
                var (ok, msg) = await _inventoryService.RestoreStockForOrderAsync(order.Id);
                if (!ok)
                {
                    await transaction.RollbackAsync();
                    return (false, msg);
                }
            }

            order.Status = targetStatus;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (true, $"Comanda {order.OrderNumber} a trecut din «{previousStatus}» în «{targetStatus}».");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return (false, $"Eroare la actualizarea statusului: {ex.Message}");
        }
    }
}
