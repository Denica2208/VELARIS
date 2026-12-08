using Microsoft.EntityFrameworkCore;
using Velaris.Store.Models;

namespace Velaris.Store.Data;

public class VelarisDbContext : DbContext
{
    public VelarisDbContext(DbContextOptions<VelarisDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<User> Users => Set<User>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<SentEmailLog> SentEmails => Set<SentEmailLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>()
            .HasIndex(c => c.Slug)
            .IsUnique();

        modelBuilder.Entity<Product>()
            .HasIndex(p => p.SKU)
            .IsUnique();

        modelBuilder.Entity<Product>()
            .HasIndex(p => p.Slug)
            .IsUnique();

        // Explicit optimistic concurrency token for SQLite (A7)
        modelBuilder.Entity<Product>()
            .Property(p => p.RowVersion)
            .IsConcurrencyToken()
            .ValueGeneratedNever();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<Order>()
            .HasIndex(o => o.OrderNumber)
            .IsUnique();

        modelBuilder.Entity<CartItem>()
            .HasIndex(c => new { c.UserId, c.SessionId, c.ProductId, c.SelectedSize });

        modelBuilder.Entity<WishlistItem>()
            .HasIndex(w => new { w.UserId, w.SessionId, w.ProductId });

        modelBuilder.Entity<PromoCode>()
            .HasIndex(p => p.Code)
            .IsUnique();

        modelBuilder.Entity<ProductReview>()
            .HasIndex(r => new { r.ProductId, r.UserId });

        modelBuilder.Entity<SentEmailLog>()
            .HasIndex(e => e.OrderNumber);
    }

    public override int SaveChanges()
    {
        BumpProductConcurrencyTokens();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        BumpProductConcurrencyTokens();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void BumpProductConcurrencyTokens()
    {
        foreach (var entry in ChangeTracker.Entries<Product>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.RowVersion == null || entry.Entity.RowVersion.Length == 0)
                {
                    entry.Entity.RowVersion = Guid.NewGuid().ToByteArray();
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                // Keep OriginalValue intact for WHERE RowVersion = @orig, set new CurrentValue for SET RowVersion = @new
                entry.Property(p => p.RowVersion).CurrentValue = Guid.NewGuid().ToByteArray();
            }
        }
    }
}
