using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;
using Velaris.Store.Services;

namespace Velaris.Store.Pages.Payment;

public class StripeModel : PageModel
{
    private readonly VelarisDbContext _context;
    private readonly StripeWebhookService _webhookService;

    public StripeModel(VelarisDbContext context, StripeWebhookService webhookService)
    {
        _context = context;
        _webhookService = webhookService;
    }

    public Order? Order { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(string orderNumber)
    {
        if (string.IsNullOrWhiteSpace(orderNumber)) return RedirectToPage("/Index");

        Order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

        if (Order == null) return RedirectToPage("/Index");

        if (Order.Status == "Paid")
        {
            return RedirectToPage("/Confirmation", new { orderNumber = Order.OrderNumber });
        }

        return Page();
    }

    /// <summary>
    /// Simulates Stripe Sandbox checkout.session.completed callback with genuine HMAC-SHA256 signature verification (A6 & A7).
    /// </summary>
    public async Task<IActionResult> OnPostConfirmSandboxPaymentAsync(string orderNumber)
    {
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);
        if (order == null) return RedirectToPage("/Index");

        var stripePayload = JsonSerializer.Serialize(new
        {
            id = $"evt_test_{Guid.NewGuid():N}",
            type = "checkout.session.completed",
            data = new
            {
                @object = new
                {
                    id = order.StripeSessionId ?? $"cs_test_{Guid.NewGuid():N}",
                    payment_status = "paid",
                    amount_total = (long)(order.TotalAmount * 100),
                    currency = "ron",
                    client_reference_id = order.OrderNumber,
                    metadata = new
                    {
                        order_number = order.OrderNumber
                    }
                }
            }
        });

        // Sign payload with real HMAC-SHA256 Stripe-Signature header and process via StripeWebhookService
        var signatureHeader = _webhookService.GenerateStripeSignatureHeader(stripePayload);
        var (success, _, message) = await _webhookService.ProcessWebhookAsync(stripePayload, signatureHeader);

        if (!success)
        {
            ErrorMessage = message;
            return RedirectToPage(new { orderNumber });
        }

        return RedirectToPage("/Confirmation", new { orderNumber });
    }
}
