using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Services;

public record RecommendedProductDto(Product Product, string Reason, int Score);

/// <summary>
/// Data-driven product recommendation engine (B2 Bonus).
/// Computes "Similar Products" and "Frequently Bought Together" dynamically from category,
/// material attributes, price proximity, GSM, and historical order co-occurrence (never manually curated).
/// </summary>
public class RecommendationService
{
    private readonly VelarisDbContext _context;

    private static readonly string[] MaterialTokens =
        { "cashmere", "merino", "wool", "linen", "cotton", "poplin", "denim", "silk", "gabardine", "oxford" };

    public RecommendationService(VelarisDbContext context)
    {
        _context = context;
    }

    public async Task<List<RecommendedProductDto>> GetRecommendationsForProductAsync(int productId, int count = 4)
    {
        var current = await _context.Products
            .Include(p => p.Category)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (current == null) return new List<RecommendedProductDto>();

        var candidates = await _context.Products
            .Include(p => p.Category)
            .AsNoTracking()
            .Where(p => p.Id != productId && p.StockLevel > 0)
            .ToListAsync();

        // 1. Compute order co-occurrence ("Frequently Bought Together") from real Orders/OrderItems
        var orderIdsContainingCurrent = await _context.OrderItems
            .Where(oi => oi.ProductId == productId)
            .Select(oi => oi.OrderId)
            .Distinct()
            .ToListAsync();

        var coOccurrenceCounts = new Dictionary<int, int>();
        if (orderIdsContainingCurrent.Any())
        {
            coOccurrenceCounts = await _context.OrderItems
                .Where(oi => orderIdsContainingCurrent.Contains(oi.OrderId) && oi.ProductId != productId)
                .GroupBy(oi => oi.ProductId)
                .Select(g => new { ProductId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ProductId, x => x.Count);
        }

        // 2. Extract normalized attribute tokens from current garment
        var currentMaterials = ExtractMaterialTokens(current.Material);
        bool currentIsMen = current.Name.Contains("Men's", StringComparison.OrdinalIgnoreCase);

        var scored = new List<RecommendedProductDto>();

        foreach (var cand in candidates)
        {
            int score = 0;
            bool boughtTogether = coOccurrenceCounts.TryGetValue(cand.Id, out int coCount) && coCount > 0;
            if (boughtTogether)
            {
                score += coCount * 40;
            }

            bool sameCategory = cand.CategoryId == current.CategoryId;
            if (sameCategory) score += 45;

            bool candIsMen = cand.Name.Contains("Men's", StringComparison.OrdinalIgnoreCase);
            if (candIsMen == currentIsMen) score += 15;

            // Material similarity
            var candMaterials = ExtractMaterialTokens(cand.Material);
            int sharedMaterials = currentMaterials.Intersect(candMaterials).Count();
            score += sharedMaterials * 20;

            // Price proximity (within ±25% or ±45%)
            if (current.Price > 0)
            {
                decimal ratioDiff = Math.Abs(cand.Price - current.Price) / current.Price;
                if (ratioDiff <= 0.25m) score += 20;
                else if (ratioDiff <= 0.45m) score += 10;
            }

            // Fabric GSM proximity
            if (Math.Abs(cand.FabricGsm - current.FabricGsm) <= 80) score += 10;

            string reason = boughtTogether
                ? "Cumpărate frecvent împreună"
                : (sameCategory && sharedMaterials > 0
                    ? "Aceeași categorie & material"
                    : (sameCategory ? "Similar din aceeași colecție" : "Asortare stil & textură"));

            scored.Add(new RecommendedProductDto(cand, reason, score));
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => Math.Abs(x.Product.Price - current.Price))
            .Take(count)
            .ToList();
    }

    private static HashSet<string> ExtractMaterialTokens(string? material)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(material)) return result;

        var lower = material.ToLowerInvariant();
        foreach (var token in MaterialTokens)
        {
            if (lower.Contains(token)) result.Add(token);
        }
        return result;
    }
}
