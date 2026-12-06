using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Velaris.Store.Data;
using Velaris.Store.Models;
using Velaris.Store.Services;
using Xunit;

namespace Velaris.Tests;

/// <summary>
/// Automated xUnit test suite covering A3, A6, A7, A9, A10, B5, B7 (Requirement A12 — 16 tests).
/// Uses real in-memory SQLite so transactions, foreign keys, and RowVersion concurrency are genuinely exercised.
/// </summary>
public class VelarisBackendTests
{
    private static (VelarisDbContext Context, SqliteConnection Connection) CreateSqliteContext()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<VelarisDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new VelarisDbContext(options);
        DbInitializer.Initialize(context);
        return (context, connection);
    }

    private static IHttpContextAccessor CreateHttpContextAccessor(string? userId = null, string sessionId = "test-session-123")
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["Cookie"] = $"{CartService.SessionCookieName}={sessionId}";

        if (!string.IsNullOrEmpty(userId))
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, "Customer")
            }, "TestAuth");
            httpContext.User = new ClaimsPrincipal(identity);
        }

        return new HttpContextAccessor { HttpContext = httpContext };
    }

    private static IConfiguration CreateTestConfig(string secret = "whsec_test_secret_velaris")
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Stripe:WebhookSecret"] = secret
            })
            .Build();
    }

    // ==================== A3: SHOPPING CART & STOCK VALIDATION ====================

    [Fact]
    public async Task T01_Cart_AddValidItem_PersistsToDatabase()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        var cart = new CartService(ctx, CreateHttpContextAccessor());

        var (success, _) = await cart.AddToCartAsync(product.Id, "M", 2);
        var items = await cart.GetCartItemsAsync();

        Assert.True(success);
        Assert.Single(items);
        Assert.Equal(2, items[0].Quantity);
        Assert.Equal("M", items[0].SelectedSize);
    }

    [Fact]
    public async Task T02_Cart_AddExceedingStock_IsRejected()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        product.StockLevel = 3;
        await ctx.SaveChangesAsync();

        var cart = new CartService(ctx, CreateHttpContextAccessor());
        var (success, msg) = await cart.AddToCartAsync(product.Id, "L", 5);

        Assert.False(success);
        Assert.Contains("Stoc insuficient", msg);
        Assert.Empty(await cart.GetCartItemsAsync());
    }

    [Fact]
    public async Task T03_Cart_UpdateQuantityToZero_RemovesItem()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        var cart = new CartService(ctx, CreateHttpContextAccessor());

        await cart.AddToCartAsync(product.Id, "S", 2);
        var item = (await cart.GetCartItemsAsync()).Single();

        var (ok, _) = await cart.UpdateQuantityAsync(item.Id, 0);
        Assert.True(ok);
        Assert.Empty(await cart.GetCartItemsAsync());
    }

    [Fact]
    public async Task T04_Cart_MergeGuestCartToUser_MigratesItemsOnLogin()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var user = await ctx.Users.FirstAsync(u => u.Role == "Customer");
        var product = await ctx.Products.FirstAsync();

        var guestCart = new CartService(ctx, CreateHttpContextAccessor(userId: null, sessionId: "guest-abc"));
        await guestCart.AddToCartAsync(product.Id, "M", 2);

        await guestCart.MergeGuestCartToUserAsync("guest-abc", user.Id);

        var userCart = new CartService(ctx, CreateHttpContextAccessor(userId: user.Id, sessionId: "guest-abc"));
        var items = await userCart.GetCartItemsAsync();

        Assert.Single(items);
        Assert.Equal(user.Id, items[0].UserId);
        Assert.Equal(2, items[0].Quantity);
    }

    // ==================== B7: CUSTOMER WISHLIST ====================

    [Fact]
    public async Task T05_Wishlist_ToggleAndMoveToCart_WorksEndToEnd()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        var accessor = CreateHttpContextAccessor();
        var cart = new CartService(ctx, accessor);
        var wishlist = new WishlistService(ctx, accessor, cart);

        var (added, _) = await wishlist.ToggleWishlistAsync(product.Id);
        Assert.True(added);
        Assert.True(await wishlist.IsInWishlistAsync(product.Id));

        var (moved, _) = await wishlist.MoveToCartAsync(product.Id, "L");
        Assert.True(moved);
        Assert.False(await wishlist.IsInWishlistAsync(product.Id));
        Assert.Single(await cart.GetCartItemsAsync());
    }

    // ==================== B5: PROMO COUPON ENGINE ====================

    [Fact]
    public async Task T06_Coupon_PercentageCodeVelaris10_CalculatesExactDiscount()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var coupons = new CouponService(ctx);

        var (valid, discount, coupon, _) = await coupons.ValidateAndCalculateDiscountAsync("velaris10", 500.00m);

        Assert.True(valid);
        Assert.Equal(50.00m, discount);
        Assert.Equal("VELARIS10", coupon?.Code);
    }

    [Fact]
    public async Task T07_Coupon_FixedCodeWelcome50_Applies50RonDiscount()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var coupons = new CouponService(ctx);

        var (valid, discount, _, _) = await coupons.ValidateAndCalculateDiscountAsync("WELCOME50", 300.00m);

        Assert.True(valid);
        Assert.Equal(50.00m, discount);
    }

    [Fact]
    public async Task T08_Coupon_ExpiredCode_IsRejected()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var coupons = new CouponService(ctx);

        var (valid, discount, _, msg) = await coupons.ValidateAndCalculateDiscountAsync("EXPIRED25", 500.00m);

        Assert.False(valid);
        Assert.Equal(0m, discount);
        Assert.Contains("expirat", msg);
    }

    [Fact]
    public async Task T09_Coupon_BelowMinOrderAmount_IsRejected()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var coupons = new CouponService(ctx);

        var (valid, discount, _, msg) = await coupons.ValidateAndCalculateDiscountAsync("CAPSULE20", 150.00m);

        Assert.False(valid);
        Assert.Equal(0m, discount);
        Assert.Contains("minimă", msg);
    }

    // ==================== A7: ATOMIC INVENTORY & ROWVERSION CONCURRENCY ====================

    [Fact]
    public async Task T10_Inventory_AtomicDeduction_ReducesStockAccurately()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        int initialStock = product.StockLevel;

        var order = new Order
        {
            OrderNumber = "VEL-TEST-1001",
            CustomerName = "Test Client",
            CustomerEmail = "client@test.com",
            ShippingAddress = "Str. Test 1",
            City = "Craiova",
            PostalCode = "200100",
            Subtotal = product.Price * 3,
            TotalAmount = product.Price * 3,
            Status = "New",
            Items = new List<OrderItem>
            {
                new() { ProductId = product.Id, SKU = product.SKU, ProductName = product.Name, SelectedSize = "M", UnitPrice = product.Price, Quantity = 3 }
            }
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        var inv = new InventoryService(ctx);
        var (ok, _) = await inv.DeductStockForOrderAsync(order.Id);

        Assert.True(ok);
        var refreshed = await ctx.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal(initialStock - 3, refreshed.StockLevel);
    }

    [Fact]
    public async Task T11_Inventory_InsufficientStockOnSecondItem_RollsBackAtomically()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var products = await ctx.Products.Take(2).ToListAsync();
        products[0].StockLevel = 10;
        products[1].StockLevel = 1;
        await ctx.SaveChangesAsync();

        var order = new Order
        {
            OrderNumber = "VEL-TEST-1002",
            CustomerName = "Test Client",
            CustomerEmail = "client@test.com",
            ShippingAddress = "Str. Test 2",
            City = "Craiova",
            PostalCode = "200100",
            Subtotal = 1000m,
            TotalAmount = 1000m,
            Status = "New",
            Items = new List<OrderItem>
            {
                new() { ProductId = products[0].Id, SKU = products[0].SKU, ProductName = products[0].Name, SelectedSize = "M", UnitPrice = 100m, Quantity = 2 },
                new() { ProductId = products[1].Id, SKU = products[1].SKU, ProductName = products[1].Name, SelectedSize = "L", UnitPrice = 100m, Quantity = 5 } // Exceeds stock!
            }
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        var inv = new InventoryService(ctx);
        var (ok, _) = await inv.DeductStockForOrderAsync(order.Id);

        Assert.False(ok);
        // Product 0 MUST remain untouched (10) because transaction rolled back atomically
        var p0 = await ctx.Products.AsNoTracking().FirstAsync(p => p.Id == products[0].Id);
        var p1 = await ctx.Products.AsNoTracking().FirstAsync(p => p.Id == products[1].Id);
        Assert.Equal(10, p0.StockLevel);
        Assert.Equal(1, p1.StockLevel);
    }

    [Fact]
    public async Task T12_Inventory_ConcurrentModification_ThrowsDbUpdateConcurrencyException()
    {
        var (ctx1, conn) = CreateSqliteContext();
        using var _ = conn;

        var options = new DbContextOptionsBuilder<VelarisDbContext>().UseSqlite(conn).Options;
        await using var ctx2 = new VelarisDbContext(options);

        // Two separate contexts read the same product with identical RowVersion
        var p1 = await ctx1.Products.FirstAsync();
        var p2 = await ctx2.Products.FirstAsync(p => p.Id == p1.Id);

        // Context 1 saves first -> updates RowVersion in SQLite
        p1.StockLevel -= 1;
        await ctx1.SaveChangesAsync();

        // Context 2 tries to save with stale RowVersion -> MUST throw DbUpdateConcurrencyException
        p2.StockLevel -= 1;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctx2.SaveChangesAsync());
    }

    // ==================== A6: STRIPE WEBHOOK HMAC-SHA256 & IDEMPOTENCY ====================

    [Fact]
    public async Task T13_StripeWebhook_ValidHmacSignature_MarksPaidAndIsIdempotent()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        int initialStock = product.StockLevel;

        var order = new Order
        {
            OrderNumber = "VEL-2026-8888",
            CustomerName = "Stripe Tester",
            CustomerEmail = "stripe@test.com",
            ShippingAddress = "Str. Unirii 10",
            City = "Bucuresti",
            PostalCode = "010101",
            Subtotal = product.Price * 2,
            TotalAmount = product.Price * 2,
            Status = "New",
            StripeSessionId = "cs_test_8888",
            Items = new List<OrderItem>
            {
                new() { ProductId = product.Id, SKU = product.SKU, ProductName = product.Name, SelectedSize = "M", UnitPrice = product.Price, Quantity = 2 }
            }
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        var inv = new InventoryService(ctx);
        var webhook = new StripeWebhookService(ctx, inv, CreateTestConfig());

        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_test_001",
            type = "checkout.session.completed",
            data = new { @object = new { id = "cs_test_8888", metadata = new { order_number = "VEL-2026-8888" } } }
        });
        var sigHeader = webhook.GenerateStripeSignatureHeader(payload);

        // First webhook delivery -> marks Paid & deducts 2 units
        var (ok1, code1, _) = await webhook.ProcessWebhookAsync(payload, sigHeader);
        Assert.True(ok1);
        Assert.Equal(200, code1);

        var updatedOrder = await ctx.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
        var updatedProduct = await ctx.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal("Paid", updatedOrder.Status);
        Assert.Equal(initialStock - 2, updatedProduct.StockLevel);

        // Second duplicate webhook delivery -> idempotent 200 OK, NO double stock deduction
        var (ok2, code2, msg2) = await webhook.ProcessWebhookAsync(payload, sigHeader);
        Assert.True(ok2);
        Assert.Equal(200, code2);
        Assert.Contains("Idempotent", msg2);

        var afterDuplicate = await ctx.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal(initialStock - 2, afterDuplicate.StockLevel);
    }

    [Fact]
    public async Task T14_StripeWebhook_InvalidOrTamperedSignature_Returns400AndLeavesOrderNew()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();

        var order = new Order
        {
            OrderNumber = "VEL-2026-9999",
            CustomerName = "Tamper Tester",
            CustomerEmail = "tamper@test.com",
            ShippingAddress = "Str. Test 9",
            City = "Craiova",
            PostalCode = "200100",
            Subtotal = product.Price,
            TotalAmount = product.Price,
            Status = "New",
            Items = new List<OrderItem>
            {
                new() { ProductId = product.Id, SKU = product.SKU, ProductName = product.Name, SelectedSize = "M", UnitPrice = product.Price, Quantity = 1 }
            }
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        var webhook = new StripeWebhookService(ctx, new InventoryService(ctx), CreateTestConfig());
        var payload = "{\"type\":\"checkout.session.completed\",\"data\":{\"object\":{\"metadata\":{\"order_number\":\"VEL-2026-9999\"}}}}";

        var (ok, statusCode, _) = await webhook.ProcessWebhookAsync(payload, "t=1700000000,v1=deadbeef0000111122223333");

        Assert.False(ok);
        Assert.Equal(400, statusCode);
        var persisted = await ctx.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
        Assert.Equal("New", persisted.Status);
    }

    // ==================== A9: ORDER LIFECYCLE STATE MACHINE ====================

    [Fact]
    public async Task T15_OrderWorkflow_ValidTransitionsSucceed_InvalidTransitionRejected()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        var order = new Order
        {
            OrderNumber = "VEL-2026-7777",
            CustomerName = "Workflow Client",
            CustomerEmail = "wf@test.com",
            ShippingAddress = "Str. Florilor 5",
            City = "Craiova",
            PostalCode = "200200",
            Subtotal = product.Price,
            TotalAmount = product.Price,
            Status = "New",
            Items = new List<OrderItem>
            {
                new() { ProductId = product.Id, SKU = product.SKU, ProductName = product.Name, SelectedSize = "L", UnitPrice = product.Price, Quantity = 1 }
            }
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        var wf = new OrderWorkflowService(ctx, new InventoryService(ctx));

        // Cannot skip directly from New -> Delivered
        var (skipOk, _) = await wf.TransitionStatusAsync(order.Id, "Delivered");
        Assert.False(skipOk);

        // Valid chain: New -> Paid -> Shipped -> Delivered
        Assert.True((await wf.TransitionStatusAsync(order.Id, "Paid")).success);
        Assert.True((await wf.TransitionStatusAsync(order.Id, "Shipped")).success);
        Assert.True((await wf.TransitionStatusAsync(order.Id, "Delivered")).success);

        // Terminal state Delivered cannot revert to New
        Assert.False((await wf.TransitionStatusAsync(order.Id, "New")).success);
    }

    // ==================== A10: ADMIN ROUTE AUTHORIZATION ====================

    [Fact]
    public void T16_AdminPages_AllRequireAuthorizeRoleAdminAttribute()
    {
        var adminPageTypes = new[]
        {
            typeof(Velaris.Store.Pages.Admin.IndexModel),
            typeof(Velaris.Store.Pages.Admin.ProductsModel),
            typeof(Velaris.Store.Pages.Admin.CategoriesModel),
            typeof(Velaris.Store.Pages.Admin.OrdersModel),
            typeof(Velaris.Store.Pages.Admin.CouponsModel)
        };

        foreach (var pageType in adminPageTypes)
        {
            var authorizeAttr = pageType.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorizeAttr);
            Assert.Equal("Admin", authorizeAttr!.Roles);
        }
    }

    [Fact]
    public async Task T17_StripeWebhook_PaymentFailedEvent_LeavesOrderUnpaidAndStockUnchanged()
    {
        var (ctx, conn) = CreateSqliteContext();
        using var _ = conn;
        var product = await ctx.Products.FirstAsync();
        int initialStock = product.StockLevel;

        var order = new Order
        {
            OrderNumber = "VEL-2026-4002",
            CustomerName = "Declined Card Client",
            CustomerEmail = "declined@test.com",
            ShippingAddress = "Str. Test 4002",
            City = "Craiova",
            PostalCode = "200100",
            Subtotal = product.Price,
            TotalAmount = product.Price,
            Status = "New",
            Items = new List<OrderItem>
            {
                new() { ProductId = product.Id, SKU = product.SKU, ProductName = product.Name, SelectedSize = "M", UnitPrice = product.Price, Quantity = 2 }
            }
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        var webhook = new StripeWebhookService(ctx, new InventoryService(ctx), CreateTestConfig());
        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_fail_4002",
            type = "payment_intent.payment_failed",
            data = new { @object = new { id = "pi_fail_4002", metadata = new { order_number = "VEL-2026-4002" } } }
        });
        var sig = webhook.GenerateStripeSignatureHeader(payload);

        var (ok, statusCode, _) = await webhook.ProcessWebhookAsync(payload, sig);

        Assert.True(ok);
        Assert.Equal(200, statusCode);

        var refreshedOrder = await ctx.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
        var refreshedProduct = await ctx.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal("New", refreshedOrder.Status);
        Assert.Equal(initialStock, refreshedProduct.StockLevel);
    }
}
