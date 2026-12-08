using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;

namespace Velaris.Store.Services;

/// <summary>
/// Stripe Sandbox Webhook processor with HMAC-SHA256 signature verification & idempotency (A6).
/// </summary>
public class StripeWebhookService
{
    private readonly VelarisDbContext _context;
    private readonly InventoryService _inventoryService;
    private readonly EmailService? _emailService;
    private readonly string _webhookSecret;
    private const long MaxToleranceSeconds = 300; // 5 minutes replay protection

    public StripeWebhookService(
        VelarisDbContext context,
        InventoryService inventoryService,
        IConfiguration configuration,
        EmailService? emailService = null)
    {
        _context = context;
        _inventoryService = inventoryService;
        _emailService = emailService;
        _webhookSecret = configuration["Stripe:WebhookSecret"]
            ?? Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET")
            ?? "whsec_velaris_sandbox_secret_2026";
    }

    /// <summary>
    /// Generates a real Stripe-format signature header: t=&lt;unix_timestamp&gt;,v1=&lt;hmac_sha256_hex&gt;.
    /// Used by the Stripe Sandbox payment simulator and automated tests.
    /// </summary>
    public string GenerateStripeSignatureHeader(string payload, long? unixTimestamp = null)
    {
        long ts = unixTimestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string signedPayload = $"{ts}.{payload}";
        byte[] keyBytes = Encoding.UTF8.GetBytes(_webhookSecret);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(signedPayload);

        using var hmac = new HMACSHA256(keyBytes);
        byte[] hash = hmac.ComputeHash(payloadBytes);
        string signatureHex = Convert.ToHexString(hash).ToLowerInvariant();

        return $"t={ts},v1={signatureHex}";
    }

    /// <summary>
    /// Verifies Stripe-Signature HMAC-SHA256 header using constant-time comparison.
    /// </summary>
    public bool VerifySignature(string payload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(payload) || string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        string? timestampStr = null;
        var signatures = new List<string>();

        foreach (var part in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;

            var key = kv[0].Trim();
            var value = kv[1].Trim();

            if (key == "t") timestampStr = value;
            else if (key == "v1") signatures.Add(value.ToLowerInvariant());
        }

        if (string.IsNullOrEmpty(timestampStr) || !long.TryParse(timestampStr, out var timestamp) || !signatures.Any())
        {
            return false;
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (Math.Abs(now - timestamp) > MaxToleranceSeconds)
        {
            return false;
        }

        string signedPayload = $"{timestamp}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_webhookSecret));
        byte[] expectedHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload));

        foreach (var sigHex in signatures)
        {
            try
            {
                byte[] providedBytes = Convert.FromHexString(sigHex);
                if (providedBytes.Length == expectedHash.Length &&
                    CryptographicOperations.FixedTimeEquals(providedBytes, expectedHash))
                {
                    return true;
                }
            }
            catch (FormatException)
            {
                // Ignore malformed hex candidate
            }
        }

        return false;
    }

    /// <summary>
    /// Processes an incoming Stripe webhook event with signature check, idempotency, and atomic stock deduction.
    /// </summary>
    public async Task<(bool success, int statusCode, string message)> ProcessWebhookAsync(string payload, string? signatureHeader)
    {
        if (!VerifySignature(payload, signatureHeader))
        {
            return (false, 400, "Invalid Stripe-Signature (HMAC-SHA256 verification failed).");
        }

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;

            if (!root.TryGetProperty("type", out var typeProp))
            {
                return (false, 400, "Missing event type in Stripe payload.");
            }

            string eventType = typeProp.GetString() ?? string.Empty;
            if (eventType != "checkout.session.completed")
            {
                // Acknowledge unhandled event types gracefully per Stripe best practices
                return (true, 200, $"Event '{eventType}' acknowledged (no action required).");
            }

            if (!root.TryGetProperty("data", out var dataElem) ||
                !dataElem.TryGetProperty("object", out var sessionObj))
            {
                return (false, 400, "Malformed Stripe checkout.session.completed payload.");
            }

            string? sessionId = sessionObj.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            string? orderNumber = null;

            if (sessionObj.TryGetProperty("metadata", out var metaElem) &&
                metaElem.TryGetProperty("order_number", out var orderNumProp))
            {
                orderNumber = orderNumProp.GetString();
            }

            if (string.IsNullOrWhiteSpace(orderNumber) &&
                sessionObj.TryGetProperty("client_reference_id", out var refProp))
            {
                orderNumber = refProp.GetString();
            }

            if (string.IsNullOrWhiteSpace(orderNumber) && string.IsNullOrWhiteSpace(sessionId))
            {
                return (false, 400, "Missing order_number or session id in webhook payload.");
            }

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o =>
                    (!string.IsNullOrEmpty(orderNumber) && o.OrderNumber == orderNumber) ||
                    (!string.IsNullOrEmpty(sessionId) && o.StripeSessionId == sessionId));

            if (order == null)
            {
                return (false, 404, $"Order '{orderNumber ?? sessionId}' not found.");
            }

            // Idempotency guard: if webhook is re-delivered for an already Paid/Shipped/Delivered order, do NOT deduct stock again
            if (order.Status is "Paid" or "Shipped" or "Delivered")
            {
                return (true, 200, $"Order {order.OrderNumber} already processed (status: {order.Status}). Idempotent OK.");
            }

            if (order.Status == "Cancelled")
            {
                return (false, 409, $"Order {order.OrderNumber} was cancelled and cannot be paid.");
            }

            // Single atomic transaction: deduct inventory (A7) + mark order Paid (A6)
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var (deducted, stockMsg) = await _inventoryService.DeductStockForOrderAsync(order.Id);
                if (!deducted)
                {
                    await transaction.RollbackAsync();
                    return (false, 409, stockMsg);
                }

                order.Status = "Paid";
                if (!string.IsNullOrWhiteSpace(sessionId))
                {
                    order.StripeSessionId = sessionId;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                // Dispatch transactional order confirmation email via Mailtrap SMTP / Outbox (B6 Bonus)
                if (_emailService != null)
                {
                    await _emailService.SendOrderConfirmationAsync(order);
                }

                return (true, 200, $"Payment confirmed for {order.OrderNumber}. Status -> Paid; inventory deducted atomically.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, 500, $"Transaction failed: {ex.Message}");
            }
        }
        catch (JsonException)
        {
            return (false, 400, "Invalid JSON payload.");
        }
    }
}
