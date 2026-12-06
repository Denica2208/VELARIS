using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Services;

/// <summary>
/// Promo discount coupon validation & calculation engine (B5 Bonus).
/// </summary>
public class CouponService
{
    private readonly VelarisDbContext _context;

    public CouponService(VelarisDbContext context)
    {
        _context = context;
    }

    public async Task<(bool isValid, decimal discountAmount, PromoCode? coupon, string message)> ValidateAndCalculateDiscountAsync(
        string? rawCode,
        decimal subtotal)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return (false, 0m, null, "Te rugăm să introduci un cod promoțional.");
        }

        var normalized = rawCode.Trim().ToUpperInvariant();
        var coupon = await _context.PromoCodes
            .FirstOrDefaultAsync(c => c.Code.ToUpper() == normalized);

        if (coupon == null)
        {
            return (false, 0m, null, $"Codul promoțional «{normalized}» nu există.");
        }

        if (!coupon.IsActive)
        {
            return (false, 0m, null, $"Codul promoțional «{normalized}» nu mai este activ.");
        }

        if (coupon.ExpiresAt.HasValue && coupon.ExpiresAt.Value < DateTime.UtcNow)
        {
            return (false, 0m, null, $"Codul promoțional «{normalized}» a expirat la {coupon.ExpiresAt.Value:dd.MM.yyyy}.");
        }

        if (coupon.MaxUses.HasValue && coupon.CurrentUses >= coupon.MaxUses.Value)
        {
            return (false, 0m, null, $"Codul promoțional «{normalized}» a atins limita maximă de utilizări.");
        }

        if (subtotal < coupon.MinOrderAmount)
        {
            return (false, 0m, null, $"Codul «{normalized}» necesită o comandă minimă de {coupon.MinOrderAmount:F2} RON.");
        }

        decimal discount;
        if (coupon.DiscountType.Equals("Fixed", StringComparison.OrdinalIgnoreCase))
        {
            discount = Math.Min(subtotal, coupon.DiscountValue);
        }
        else
        {
            // Percentage discount
            discount = Math.Round(subtotal * (coupon.DiscountValue / 100m), 2, MidpointRounding.AwayFromZero);
            discount = Math.Min(subtotal, discount);
        }

        string label = coupon.DiscountType.Equals("Fixed", StringComparison.OrdinalIgnoreCase)
            ? $"{coupon.DiscountValue:F2} RON"
            : $"{coupon.DiscountValue:0.#}%";

        return (true, discount, coupon, $"Cuponul «{coupon.Code}» ({label}) a fost aplicat! Economisești {discount:F2} RON.");
    }

    public async Task IncrementUsageAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return;

        var normalized = code.Trim().ToUpperInvariant();
        var coupon = await _context.PromoCodes
            .FirstOrDefaultAsync(c => c.Code.ToUpper() == normalized);

        if (coupon != null)
        {
            coupon.CurrentUses += 1;
            await _context.SaveChangesAsync();
        }
    }
}
