using System.Net;
using System.Net.Mail;
using System.Text;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Services;

/// <summary>
/// Transactional email service supporting Mailtrap SMTP + persistent Sandbox Outbox audit log (B6 Bonus).
/// </summary>
public class EmailService
{
    private readonly VelarisDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;

    public EmailService(VelarisDbContext context, IConfiguration configuration, ILogger<EmailService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<SentEmailLog> SendOrderConfirmationAsync(Order order)
    {
        var subject = $"VELARIS — Confirmare Comandă {order.OrderNumber} ({order.TotalAmount:F2} RON)";
        var htmlBody = BuildOrderReceiptHtml(order);

        var smtpHost = _configuration["Mailtrap:Host"] ?? Environment.GetEnvironmentVariable("MAILTRAP_HOST") ?? "sandbox.smtp.mailtrap.io";
        var smtpPortStr = _configuration["Mailtrap:Port"] ?? Environment.GetEnvironmentVariable("MAILTRAP_PORT") ?? "2525";
        var smtpUser = _configuration["Mailtrap:Username"] ?? Environment.GetEnvironmentVariable("MAILTRAP_USERNAME");
        var smtpPass = _configuration["Mailtrap:Password"] ?? Environment.GetEnvironmentVariable("MAILTRAP_PASSWORD");
        var fromEmail = _configuration["Mailtrap:From"] ?? Environment.GetEnvironmentVariable("MAILTRAP_FROM") ?? "orders@velaris-atelier.test";

        string provider = "Mailtrap SMTP";
        string status = "Captured in Local Sandbox Outbox (configure MAILTRAP_USERNAME to relay)";

        if (!string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass) && int.TryParse(smtpPortStr, out int smtpPort))
        {
            try
            {
                using var client = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = true,
                    Timeout = 8000
                };

                using var mail = new MailMessage(fromEmail, order.CustomerEmail, subject, htmlBody)
                {
                    IsBodyHtml = true
                };

                await client.SendMailAsync(mail);
                status = $"Delivered via Mailtrap SMTP ({smtpHost}:{smtpPort})";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Mailtrap SMTP relay failed for order {OrderNumber}; persisted in Sandbox Outbox.", order.OrderNumber);
                status = $"SMTP Fallback Captured ({ex.Message})";
            }
        }

        var log = new SentEmailLog
        {
            RecipientEmail = order.CustomerEmail,
            Subject = subject,
            HtmlBody = htmlBody,
            OrderNumber = order.OrderNumber,
            DeliveryProvider = provider,
            Status = status,
            SentAt = DateTime.UtcNow
        };

        _context.SentEmails.Add(log);
        await _context.SaveChangesAsync();

        return log;
    }

    private static string BuildOrderReceiptHtml(Order order)
    {
        var sb = new StringBuilder();
        sb.Append("<div style='font-family:sans-serif;max-width:600px;margin:auto;background:#0D1017;color:#F8FAFC;padding:24px;border-radius:16px;border:1px solid #E5B869;'>");
        sb.Append("<h2 style='color:#E5B869;margin-top:0;'>VELARIS. — Confirmare Comandă</h2>");
        sb.Append($"<p>Bună, <strong>{WebUtility.HtmlEncode(order.CustomerName)}</strong>!</p>");
        sb.Append($"<p>Plata pentru comanda <strong>{WebUtility.HtmlEncode(order.OrderNumber)}</strong> a fost confirmată cu succes.</p>");
        sb.Append("<table style='width:100%;border-collapse:collapse;margin:16px 0;font-size:13px;'>");
        sb.Append("<tr style='border-bottom:1px solid #334155;color:#E5B869;'><th align='left'>Produs</th><th align='center'>Mărime</th><th align='center'>Cant.</th><th align='right'>Preț</th></tr>");
        foreach (var item in order.Items)
        {
            sb.Append($"<tr style='border-bottom:1px solid #1E293B;'><td>{WebUtility.HtmlEncode(item.ProductName)}</td><td align='center'>{WebUtility.HtmlEncode(item.SelectedSize)}</td><td align='center'>{item.Quantity}</td><td align='right'>{(item.UnitPrice * item.Quantity):F2} RON</td></tr>");
        }
        sb.Append("</table>");
        if (order.DiscountAmount > 0)
        {
            sb.Append($"<p style='color:#4EBA87;'>Discount cupon ({WebUtility.HtmlEncode(order.PromoCodeUsed ?? "")}): -{order.DiscountAmount:F2} RON</p>");
        }
        sb.Append($"<p>Livrare ({WebUtility.HtmlEncode(order.DeliveryMethod)}): {order.ShippingCost:F2} RON</p>");
        sb.Append($"<p style='font-size:16px;font-weight:bold;color:#E5B869;'>Total Achitat: {order.TotalAmount:F2} RON</p>");
        sb.Append($"<p style='font-size:12px;color:#94A3B8;'>Adresă livrare: {WebUtility.HtmlEncode(order.ShippingAddress)}, {WebUtility.HtmlEncode(order.City)} ({WebUtility.HtmlEncode(order.PostalCode)})</p>");
        sb.Append("</div>");
        return sb.ToString();
    }
}
