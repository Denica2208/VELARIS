using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class CouponsModel : PageModel
{
    private readonly VelarisDbContext _context;

    public CouponsModel(VelarisDbContext context)
    {
        _context = context;
    }

    public List<PromoCode> Coupons { get; set; } = new();

    [TempData] public string? SuccessMessage { get; set; }
    [TempData] public string? ErrorMessage { get; set; }

    public async Task OnGetAsync()
    {
        Coupons = await _context.PromoCodes.OrderByDescending(c => c.CreatedAt).ToListAsync();
    }

    public async Task<IActionResult> OnPostCreateAsync(string code, string discountType, decimal discountValue, decimal minOrderAmount, int validDays)
    {
        if (string.IsNullOrWhiteSpace(code) || discountValue <= 0)
        {
            ErrorMessage = "Codul și valoarea reducerii sunt obligatorii.";
            return RedirectToPage();
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await _context.PromoCodes.AnyAsync(c => c.Code == normalized))
        {
            ErrorMessage = $"Cuponul «{normalized}» există deja.";
            return RedirectToPage();
        }

        _context.PromoCodes.Add(new PromoCode
        {
            Code = normalized,
            DiscountType = discountType == "Fixed" ? "Fixed" : "Percentage",
            DiscountValue = discountValue,
            MinOrderAmount = Math.Max(0, minOrderAmount),
            IsActive = true,
            ExpiresAt = validDays > 0 ? DateTime.UtcNow.AddDays(validDays) : null,
            MaxUses = 500
        });

        await _context.SaveChangesAsync();
        SuccessMessage = $"Cuponul promoțional «{normalized}» a fost creat.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var coupon = await _context.PromoCodes.FindAsync(id);
        if (coupon != null)
        {
            coupon.IsActive = !coupon.IsActive;
            await _context.SaveChangesAsync();
            SuccessMessage = $"Cuponul «{coupon.Code}» este acum {(coupon.IsActive ? "Activ" : "Dezactivat")}.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var coupon = await _context.PromoCodes.FindAsync(id);
        if (coupon != null)
        {
            _context.PromoCodes.Remove(coupon);
            await _context.SaveChangesAsync();
            SuccessMessage = $"Cuponul «{coupon.Code}» a fost șters.";
        }
        return RedirectToPage();
    }
}
