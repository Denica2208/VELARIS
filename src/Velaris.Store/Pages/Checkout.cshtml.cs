using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;
using Velaris.Store.Services;

namespace Velaris.Store.Pages;

public class CheckoutModel : PageModel
{
    private readonly VelarisDbContext _context;
    private readonly CartService _cartService;
    private readonly CouponService _couponService;

    public CheckoutModel(VelarisDbContext context, CartService cartService, CouponService couponService)
    {
        _context = context;
        _cartService = cartService;
        _couponService = couponService;
    }

    [BindProperty]
    [Required(ErrorMessage = "Numele complet este obligatoriu.")]
    [Display(Name = "Nume și Prenume")]
    public string CustomerName { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Adresa de email este obligatorie.")]
    [EmailAddress(ErrorMessage = "Adresă de email invalidă.")]
    [Display(Name = "Adresă Email")]
    public string CustomerEmail { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Adresa de livrare este obligatorie.")]
    [Display(Name = "Adresă de Livrare")]
    public string ShippingAddress { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Orașul este obligatoriu.")]
    [Display(Name = "Oraș")]
    public string City { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Codul poștal este obligatoriu.")]
    [Display(Name = "Cod Poștal")]
    public string PostalCode { get; set; } = string.Empty;

    [BindProperty]
    [Required]
    [Display(Name = "Metodă de Livrare")]
    public string DeliveryMethod { get; set; } = "Fan Courier Standard";

    [BindProperty]
    [Display(Name = "Cod Promoțional (B5)")]
    public string? PromoCode { get; set; }

    public decimal AppliedDiscount { get; set; }
    public string? CouponFeedback { get; set; }
    public bool CouponValid { get; set; }

    public List<CartItem> CartItems { get; set; } = new();

    public decimal Subtotal => CartItems.Sum(i => (i.Product?.Price ?? 0m) * i.Quantity);
    public decimal ShippingCost => DeliveryMethod == "DPD Express Priority" ? 30.00m : (Subtotal >= 300m ? 0.00m : 15.00m);
    public decimal TotalAmount => Math.Max(0m, Subtotal - AppliedDiscount) + ShippingCost;

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        CartItems = await _cartService.GetCartItemsAsync();
        if (!CartItems.Any())
        {
            return RedirectToPage("/Cart");
        }

        var userId = _cartService.GetCurrentUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            var user = await _context.Users.FindAsync(userId);
            if (user != null)
            {
                CustomerName = user.FullName;
                CustomerEmail = user.Email;
                ShippingAddress = user.ShippingAddress;
                City = string.IsNullOrWhiteSpace(user.City) ? "București" : user.City;
                PostalCode = string.IsNullOrWhiteSpace(user.PostalCode) ? "010101" : user.PostalCode;
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostApplyCouponAsync()
    {
        CartItems = await _cartService.GetCartItemsAsync();
        if (!CartItems.Any()) return RedirectToPage("/Cart");

        // Clear validation errors for shipping inputs when only testing coupon code
        ModelState.Clear();

        var (isValid, discount, coupon, message) = await _couponService.ValidateAndCalculateDiscountAsync(PromoCode, Subtotal);
        CouponValid = isValid;
        AppliedDiscount = discount;
        CouponFeedback = message;
        if (isValid && coupon != null)
        {
            PromoCode = coupon.Code;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        CartItems = await _cartService.GetCartItemsAsync();
        if (!CartItems.Any())
        {
            return RedirectToPage("/Cart");
        }

        // Re-validate promo code server-side (B5)
        decimal discountAmount = 0m;
        string? appliedCode = null;
        if (!string.IsNullOrWhiteSpace(PromoCode))
        {
            var (isValid, discount, coupon, message) = await _couponService.ValidateAndCalculateDiscountAsync(PromoCode, Subtotal);
            if (!isValid)
            {
                CouponValid = false;
                CouponFeedback = message;
                ErrorMessage = message;
                return Page();
            }

            discountAmount = discount;
            appliedCode = coupon?.Code;
            AppliedDiscount = discount;
            CouponValid = true;
            CouponFeedback = message;
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        foreach (var item in CartItems)
        {
            if (item.Product == null || item.Quantity > item.Product.StockLevel)
            {
                ErrorMessage = $"Stoc insuficient pentru «{item.Product?.Name ?? "Produs"}». Te rugăm să ajustezi coșul.";
                return Page();
            }
        }

        decimal shippingFee = DeliveryMethod == "DPD Express Priority"
            ? 30.00m
            : (Subtotal >= 300m ? 0.00m : 15.00m);

        decimal finalTotal = Math.Max(0m, Subtotal - discountAmount) + shippingFee;

        string orderNumber;
        do
        {
            orderNumber = $"VEL-2026-{Random.Shared.Next(1000, 9999)}";
        } while (await _context.Orders.AnyAsync(o => o.OrderNumber == orderNumber));

        var userId = _cartService.GetCurrentUserId();

        var order = new Order
        {
            OrderNumber = orderNumber,
            UserId = userId,
            CustomerEmail = CustomerEmail.Trim(),
            CustomerName = CustomerName.Trim(),
            ShippingAddress = ShippingAddress.Trim(),
            City = City.Trim(),
            PostalCode = PostalCode.Trim(),
            DeliveryMethod = DeliveryMethod,
            Subtotal = Subtotal,
            ShippingCost = shippingFee,
            DiscountAmount = discountAmount,
            PromoCodeUsed = appliedCode,
            TotalAmount = finalTotal,
            Status = "New",
            StripeSessionId = $"cs_test_velaris_{Guid.NewGuid():N}",
            CreatedAt = DateTime.UtcNow
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        foreach (var item in CartItems)
        {
            _context.OrderItems.Add(new OrderItem
            {
                OrderId = order.Id,
                ProductId = item.ProductId,
                ProductName = item.Product?.Name ?? "Garment",
                SKU = item.Product?.SKU ?? "SKU",
                SelectedSize = item.SelectedSize,
                UnitPrice = item.Product?.Price ?? 0m,
                Quantity = item.Quantity
            });
        }

        await _context.SaveChangesAsync();

        if (!string.IsNullOrEmpty(appliedCode))
        {
            await _couponService.IncrementUsageAsync(appliedCode);
        }

        await _cartService.ClearCartAsync();

        // Redirect to Stripe Sandbox Payment step (A6)
        return RedirectToPage("/Payment/Stripe", new { orderNumber });
    }
}
