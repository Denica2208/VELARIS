using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class ProductsModel : PageModel
{
    private readonly VelarisDbContext _context;
    private readonly IWebHostEnvironment _env;

    public ProductsModel(VelarisDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    public List<Product> Products { get; set; } = new();
    public List<Category> Categories { get; set; } = new();

    [BindProperty]
    public NewProductInput Input { get; set; } = new();

    [BindProperty]
    public IFormFile? ImageFile { get; set; }

    [TempData]
    public string? SuccessMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public class NewProductInput
    {
        [Required] public string SKU { get; set; } = string.Empty;
        [Required] public string Name { get; set; } = string.Empty;
        [Required] public int CategoryId { get; set; }
        [Range(1, 50000)] public decimal Price { get; set; } = 350.00m;
        [Range(0, 10000)] public int StockLevel { get; set; } = 20;
        public int FabricGsm { get; set; } = 320;
        public string Material { get; set; } = "100% Italian Merino Wool";
        public string Description { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = "/images/products/vel-hod-01.jpg";
    }

    public async Task OnGetAsync()
    {
        Categories = await _context.Categories.OrderBy(c => c.Name).ToListAsync();
        Products = await _context.Products
            .Include(p => p.Category)
            .OrderByDescending(p => p.Id)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        if (!ModelState.IsValid)
        {
            ErrorMessage = "Te rugăm să completezi toate câmpurile obligatorii (SKU, Nume, Categorie, Preț, Stoc).";
            return RedirectToPage();
        }

        var normalizedSku = Input.SKU.Trim().ToUpperInvariant();
        if (await _context.Products.AnyAsync(p => p.SKU == normalizedSku))
        {
            ErrorMessage = $"Există deja un produs cu SKU «{normalizedSku}».";
            return RedirectToPage();
        }

        var baseSlug = Input.Name.Trim().ToLowerInvariant()
            .Replace("—", "-")
            .Replace(" ", "-")
            .Replace("--", "-");
        var slug = $"{baseSlug}-{Random.Shared.Next(100, 999)}";

        string resolvedImageUrl = string.IsNullOrWhiteSpace(Input.ImageUrl) ? "/images/products/vel-hod-01.jpg" : Input.ImageUrl.Trim();

        // Handle real image upload if provided (A9)
        if (ImageFile != null && ImageFile.Length > 0)
        {
            var ext = Path.GetExtension(ImageFile.FileName).ToLowerInvariant();
            var allowedExts = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            if (!allowedExts.Contains(ext) || ImageFile.Length > 5 * 1024 * 1024)
            {
                ErrorMessage = "Imagine invalidă: acceptăm doar .jpg, .jpeg, .png, .webp (maxim 5 MB).";
                return RedirectToPage();
            }

            var safeFileName = $"{normalizedSku.ToLowerInvariant()}-{Guid.NewGuid().ToString("N")[..6]}{ext}";
            var uploadDir = Path.Combine(_env.WebRootPath, "images", "products");
            Directory.CreateDirectory(uploadDir);
            var filePath = Path.Combine(uploadDir, safeFileName);

            await using var stream = new FileStream(filePath, FileMode.Create);
            await ImageFile.CopyToAsync(stream);
            resolvedImageUrl = $"/images/products/{safeFileName}";
        }

        var product = new Product
        {
            SKU = normalizedSku,
            Name = Input.Name.Trim(),
            Slug = slug,
            CategoryId = Input.CategoryId,
            Price = Input.Price,
            StockLevel = Input.StockLevel,
            FabricGsm = Input.FabricGsm,
            Material = string.IsNullOrWhiteSpace(Input.Material) ? "100% Organic Textile" : Input.Material.Trim(),
            Description = Input.Description.Trim(),
            ImageUrl = resolvedImageUrl,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        SuccessMessage = $"Produsul «{product.Name}» ({product.SKU}) a fost creat cu succes!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, string name, decimal price, int stockLevel)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null)
        {
            ErrorMessage = "Produsul nu a fost găsit.";
            return RedirectToPage();
        }

        if (price <= 0 || stockLevel < 0 || string.IsNullOrWhiteSpace(name))
        {
            ErrorMessage = "Date invalide: prețul trebuie > 0, stocul >= 0, iar numele nu poate fi gol.";
            return RedirectToPage();
        }

        product.Name = name.Trim();
        product.Price = price;
        product.StockLevel = stockLevel;

        try
        {
            await _context.SaveChangesAsync();
            SuccessMessage = $"Produsul «{product.Name}» a fost actualizat (Preț: {price:F2} RON, Stoc: {stockLevel} buc.).";
        }
        catch (DbUpdateConcurrencyException)
        {
            ErrorMessage = "Conflict de concurență (RowVersion): produsul a fost modificat simultan. Reîncarcă pagina.";
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null)
        {
            ErrorMessage = "Produsul nu a fost găsit.";
            return RedirectToPage();
        }

        var hasOrders = await _context.OrderItems.AnyAsync(oi => oi.ProductId == id);
        if (hasOrders)
        {
            product.StockLevel = 0;
            await _context.SaveChangesAsync();
            SuccessMessage = $"Produsul «{product.Name}» apare în comenzi istorice, deci stocul a fost setat pe 0 (dezactivat) pentru integritatea datelor.";
            return RedirectToPage();
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();

        SuccessMessage = $"Produsul «{product.Name}» a fost șters din catalog.";
        return RedirectToPage();
    }
}
