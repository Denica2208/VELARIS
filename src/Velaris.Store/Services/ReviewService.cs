using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Services;

public record ProductRatingSummary(double AverageRating, int ReviewCount);

/// <summary>
/// Customer reviews & verified-purchase rating engine with Admin moderation (B3 Bonus).
/// </summary>
public class ReviewService
{
    private readonly VelarisDbContext _context;

    private static readonly string[] VerifiedOrderStatuses = { "Paid", "Shipped", "Delivered" };

    public ReviewService(VelarisDbContext context)
    {
        _context = context;
    }

    public async Task<bool> HasUserPurchasedProductAsync(string? userId, int productId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;

        return await _context.Orders
            .Where(o => o.UserId == userId && VerifiedOrderStatuses.Contains(o.Status))
            .SelectMany(o => o.Items)
            .AnyAsync(i => i.ProductId == productId);
    }

    public async Task<(bool success, string message)> SubmitReviewAsync(
        string? userId,
        string? authorName,
        int productId,
        int rating,
        string? comment)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return (false, "Trebuie să fii autentificat pentru a lăsa o recenzie.");
        }

        if (rating < 1 || rating > 5)
        {
            return (false, "Nota trebuie să fie între 1 și 5 stele.");
        }

        if (string.IsNullOrWhiteSpace(comment) || comment.Trim().Length < 5)
        {
            return (false, "Te rugăm să scrii o recenzie de cel puțin 5 caractere.");
        }

        bool verifiedBuyer = await HasUserPurchasedProductAsync(userId, productId);
        if (!verifiedBuyer)
        {
            return (false, "Doar clienții care au cumpărat și achitat acest produs pot lăsa o recenzie (B3).");
        }

        var existing = await _context.ProductReviews
            .FirstOrDefaultAsync(r => r.ProductId == productId && r.UserId == userId);

        if (existing != null)
        {
            existing.Rating = rating;
            existing.Comment = comment.Trim();
            existing.CreatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return (true, "Recenzia ta a fost actualizată cu succes!");
        }

        _context.ProductReviews.Add(new ProductReview
        {
            ProductId = productId,
            UserId = userId,
            AuthorName = string.IsNullOrWhiteSpace(authorName) ? "Client Verificat" : authorName.Trim(),
            Rating = rating,
            Comment = comment.Trim(),
            IsHidden = false,
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        return (true, "Îți mulțumim! Recenzia ta verificată a fost publicată.");
    }

    public async Task<List<ProductReview>> GetVisibleReviewsForProductAsync(int productId)
    {
        return await _context.ProductReviews
            .AsNoTracking()
            .Where(r => r.ProductId == productId && !r.IsHidden)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<Dictionary<int, ProductRatingSummary>> GetCatalogRatingSummariesAsync()
    {
        var grouped = await _context.ProductReviews
            .AsNoTracking()
            .Where(r => !r.IsHidden)
            .GroupBy(r => r.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Avg = g.Average(x => x.Rating),
                Count = g.Count()
            })
            .ToListAsync();

        return grouped.ToDictionary(
            x => x.ProductId,
            x => new ProductRatingSummary(Math.Round(x.Avg, 1), x.Count));
    }

    public async Task<(bool success, string message)> ToggleHideReviewAsync(int reviewId)
    {
        var review = await _context.ProductReviews.FindAsync(reviewId);
        if (review == null) return (false, "Recenzia nu a fost găsită.");

        review.IsHidden = !review.IsHidden;
        await _context.SaveChangesAsync();

        return (true, review.IsHidden
            ? $"Recenzia #{review.Id} a fost ascunsă din magazin."
            : $"Recenzia #{review.Id} a fost restaurată ca vizibilă.");
    }
}
