using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;

namespace Velaris.Store.Services;

/// <summary>
/// Handles atomic stock deduction and optimistic concurrency locking via Product.RowVersion (A7).
/// </summary>
public class InventoryService
{
    private readonly VelarisDbContext _context;
    private const int MaxConcurrencyRetries = 3;

    public InventoryService(VelarisDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Atomically deducts stock for all items in an order within a single database transaction.
    /// Protects against overselling using Product.RowVersion optimistic concurrency checks.
    /// </summary>
    public async Task<(bool success, string message)> DeductStockForOrderAsync(int orderId)
    {
        for (int attempt = 1; attempt <= MaxConcurrencyRetries; attempt++)
        {
            var ownsTransaction = _context.Database.CurrentTransaction == null;
            await using var transaction = ownsTransaction
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                var order = await _context.Orders
                    .Include(o => o.Items)
                    .FirstOrDefaultAsync(o => o.Id == orderId);

                if (order == null)
                {
                    return (false, "Comanda nu a fost găsită.");
                }

                if (!order.Items.Any())
                {
                    return (false, "Comanda nu conține produse.");
                }

                // Group quantities by ProductId in case multiple sizes of same SKU are ordered
                var requestedByProduct = order.Items
                    .GroupBy(i => i.ProductId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

                var productIds = requestedByProduct.Keys.ToList();
                var products = await _context.Products
                    .Where(p => productIds.Contains(p.Id))
                    .ToListAsync();

                // Verify sufficient stock for ALL products before mutating any row
                foreach (var (productId, qtyNeeded) in requestedByProduct)
                {
                    var product = products.FirstOrDefault(p => p.Id == productId);
                    if (product == null)
                    {
                        if (transaction != null) await transaction.RollbackAsync();
                        return (false, $"Produsul #{productId} nu mai există în catalog.");
                    }

                    if (product.StockLevel < qtyNeeded)
                    {
                        if (transaction != null) await transaction.RollbackAsync();
                        return (false, $"Stoc insuficient pentru «{product.Name}»: disponibil {product.StockLevel}, necesar {qtyNeeded}. Tranzacția a fost anulată atomic.");
                    }
                }

                // Deduct stock — VelarisDbContext.SaveChangesAsync automatically enforces RowVersion WHERE predicate
                foreach (var product in products)
                {
                    product.StockLevel -= requestedByProduct[product.Id];
                }

                await _context.SaveChangesAsync();

                if (transaction != null)
                {
                    await transaction.CommitAsync();
                }

                return (true, "Stocul a fost actualizat atomic cu succes.");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync();
                }

                // Detach stale tracked product entries before retrying
                foreach (var entry in _context.ChangeTracker.Entries().ToList())
                {
                    entry.State = EntityState.Detached;
                }

                if (attempt == MaxConcurrencyRetries)
                {
                    return (false, "Conflict de concurență la actualizarea stocului (RowVersion mismatch). Te rugăm să reîncerci.");
                }
            }
        }

        return (false, "Nu s-a putut actualiza stocul.");
    }

    /// <summary>
    /// Atomically restores stock when a Paid order is cancelled.
    /// </summary>
    public async Task<(bool success, string message)> RestoreStockForOrderAsync(int orderId)
    {
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return (false, "Comanda nu a fost găsită.");

            var restoreByProduct = order.Items
                .GroupBy(i => i.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            var products = await _context.Products
                .Where(p => restoreByProduct.Keys.Contains(p.Id))
                .ToListAsync();

            foreach (var product in products)
            {
                product.StockLevel += restoreByProduct[product.Id];
            }

            await _context.SaveChangesAsync();
            if (transaction != null) await transaction.CommitAsync();

            return (true, "Stocul a fost restaurat în inventar.");
        }
        catch (Exception ex)
        {
            if (transaction != null) await transaction.RollbackAsync();
            return (false, $"Eroare la restaurarea stocului: {ex.Message}");
        }
    }
}
