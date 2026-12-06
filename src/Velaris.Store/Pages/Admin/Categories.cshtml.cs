using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class CategoriesModel : PageModel
{
    private readonly VelarisDbContext _context;

    public CategoriesModel(VelarisDbContext context)
    {
        _context = context;
    }

    public List<Category> Categories { get; set; } = new();

    [BindProperty]
    public CategoryInput Input { get; set; } = new();

    [TempData] public string? SuccessMessage { get; set; }
    [TempData] public string? ErrorMessage { get; set; }

    public class CategoryInput
    {
        [Required] public string Name { get; set; } = string.Empty;
        [Required] public string Slug { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public async Task OnGetAsync()
    {
        Categories = await _context.Categories
            .Include(c => c.Products)
            .OrderBy(c => c.Id)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        if (!ModelState.IsValid)
        {
            ErrorMessage = "Numele și slug-ul categoriei sunt obligatorii.";
            return RedirectToPage();
        }

        var slug = Input.Slug.Trim().ToLowerInvariant().Replace(" ", "-");
        if (await _context.Categories.AnyAsync(c => c.Slug == slug))
        {
            ErrorMessage = $"Există deja o categorie cu slug-ul «{slug}».";
            return RedirectToPage();
        }

        _context.Categories.Add(new Category
        {
            Name = Input.Name.Trim(),
            Slug = slug,
            Description = Input.Description.Trim()
        });
        await _context.SaveChangesAsync();

        SuccessMessage = $"Categoria «{Input.Name.Trim()}» a fost creată cu succes.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, string name, string description)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null || string.IsNullOrWhiteSpace(name))
        {
            ErrorMessage = "Categoria nu a fost găsită sau numele este gol.";
            return RedirectToPage();
        }

        category.Name = name.Trim();
        category.Description = description?.Trim() ?? string.Empty;
        await _context.SaveChangesAsync();

        SuccessMessage = $"Categoria «{category.Name}» a fost actualizată.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var category = await _context.Categories
            .Include(c => c.Products)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (category == null)
        {
            ErrorMessage = "Categoria nu a fost găsită.";
            return RedirectToPage();
        }

        if (category.Products.Any())
        {
            ErrorMessage = $"Nu poți șterge categoria «{category.Name}» deoarece conține {category.Products.Count} produse active.";
            return RedirectToPage();
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync();

        SuccessMessage = $"Categoria «{category.Name}» a fost ștearsă.";
        return RedirectToPage();
    }
}
