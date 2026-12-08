using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Velaris.Store.Models;

public class Category
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Slug { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    public List<Product> Products { get; set; } = new();
}

public class Product
{
    public int Id { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    [Required, MaxLength(32)]
    public string SKU { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string Slug { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    public int StockLevel { get; set; }

    public int FabricGsm { get; set; }

    public string Material { get; set; } = "100% GOTS Organic Cotton";

    public string ImageUrl { get; set; } = string.Empty;

    // Optimistic concurrency token (A7) — managed explicitly for SQLite compatibility
    [ConcurrencyCheck]
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();
}

public class User
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = "Customer";

    public string ShippingAddress { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CartItem
{
    public int Id { get; set; }

    public string? UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(128)]
    public string? SessionId { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; } = 1;

    [MaxLength(16)]
    public string SelectedSize { get; set; } = "M";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class WishlistItem
{
    public int Id { get; set; }

    public string? UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(128)]
    public string? SessionId { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Order
{
    public int Id { get; set; }

    [Required, MaxLength(32)]
    public string OrderNumber { get; set; } = string.Empty;

    public string? UserId { get; set; }
    public User? User { get; set; }

    [Required, EmailAddress, MaxLength(128)]
    public string CustomerEmail { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MaxLength(256)]
    public string ShippingAddress { get; set; } = string.Empty;

    [Required, MaxLength(64)]
    public string City { get; set; } = string.Empty;

    [Required, MaxLength(32)]
    public string PostalCode { get; set; } = string.Empty;

    [Required, MaxLength(64)]
    public string DeliveryMethod { get; set; } = "Fan Courier Standard";

    [Column(TypeName = "decimal(10,2)")]
    public decimal Subtotal { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal ShippingCost { get; set; } = 15.00m;

    [Column(TypeName = "decimal(10,2)")]
    public decimal DiscountAmount { get; set; } = 0.00m;

    [MaxLength(32)]
    public string? PromoCodeUsed { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal TotalAmount { get; set; }

    [Required, MaxLength(32)]
    public string Status { get; set; } = "New"; // New, Paid, Shipped, Delivered, Cancelled

    [MaxLength(128)]
    public string? StripeSessionId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<OrderItem> Items { get; set; } = new();
}

public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    [Required, MaxLength(32)]
    public string SKU { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(16)]
    public string SelectedSize { get; set; } = "M";

    [Column(TypeName = "decimal(10,2)")]
    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; } = 1;
}

/// <summary>
/// Promo discount coupon entity (B5 Bonus).
/// </summary>
public class PromoCode
{
    public int Id { get; set; }

    [Required, MaxLength(32)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(16)]
    public string DiscountType { get; set; } = "Percentage"; // "Percentage" or "Fixed"

    [Column(TypeName = "decimal(10,2)")]
    public decimal DiscountValue { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal MinOrderAmount { get; set; } = 0.00m;

    public bool IsActive { get; set; } = true;

    public DateTime? ExpiresAt { get; set; }

    public int? MaxUses { get; set; }

    public int CurrentUses { get; set; } = 0;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Customer product review & rating entity (B3 Bonus).
/// Only verified buyers may submit a review; administrators can hide/unhide reviews.
/// </summary>
public class ProductReview
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public User? User { get; set; }

    [Required, MaxLength(128)]
    public string AuthorName { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Rating { get; set; } = 5;

    [Required, MaxLength(1000)]
    public string Comment { get; set; } = string.Empty;

    public bool IsHidden { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Audit log & sandbox outbox for transactional order confirmation emails (B6 Bonus).
/// </summary>
public class SentEmailLog
{
    public int Id { get; set; }

    [Required, MaxLength(128)]
    public string RecipientEmail { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    public string HtmlBody { get; set; } = string.Empty;

    [MaxLength(32)]
    public string OrderNumber { get; set; } = string.Empty;

    [MaxLength(64)]
    public string DeliveryProvider { get; set; } = "Mailtrap SMTP";

    [MaxLength(64)]
    public string Status { get; set; } = "Captured (Sandbox)";

    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}
