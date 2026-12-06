using System.Text;
using Microsoft.AspNetCore.Mvc;
using Velaris.Store.Services;

namespace Velaris.Store.Controllers;

/// <summary>
/// Stripe Sandbox Webhook Endpoint (A6): POST /api/stripe/webhook
/// Verifies HMAC-SHA256 Stripe-Signature header and transitions orders atomically.
/// </summary>
[ApiController]
[Route("api/stripe/webhook")]
public class StripeWebhookController : ControllerBase
{
    private readonly StripeWebhookService _webhookService;

    public StripeWebhookController(StripeWebhookService webhookService)
    {
        _webhookService = webhookService;
    }

    [HttpPost]
    public async Task<IActionResult> HandleWebhook()
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawPayload = await reader.ReadToEndAsync();
        var signatureHeader = Request.Headers["Stripe-Signature"].FirstOrDefault();

        var (success, statusCode, message) = await _webhookService.ProcessWebhookAsync(rawPayload, signatureHeader);

        return StatusCode(statusCode, new
        {
            received = success,
            message
        });
    }
}
