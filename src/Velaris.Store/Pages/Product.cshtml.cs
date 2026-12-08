using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;
using Velaris.Store.Services;

namespace Velaris.Store.Pages;

public class ProductModel : PageModel
{
    private readonly VelarisDbContext _context;
    private readonly CartService _cartService;
    private readonly WishlistService _wishlistService;
    private readonly RecommendationService _recommendationService;
    private readonly ReviewService _reviewService;

    public ProductModel(
        VelarisDbContext context,
        CartService cartService,
        WishlistService wishlistService,
        RecommendationService recommendationService,
        ReviewService reviewService)
    {
        _context = context;
        _cartService = cartService;
        _wishlistService = wishlistService;
        _recommendationService = recommendationService;
        _reviewService = reviewService;
    }

    public Product? Product { get; set; }
    public bool IsInWishlist { get; set; }
    public List<RecommendedProductDto> Recommendations { get; set; } = new();
    public List<ProductReview> Reviews { get; set; } = new();
    public double AverageRating { get; set; }
    public bool CanReview { get; set; }

    [TempData]
    public string? SuccessMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return RedirectToPage("/Index");
        }

        Product = await _context.Products
            .Include(p => p.Category)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug);

        if (Product == null)
        {
            return NotFound();
        }

        IsInWishlist = await _wishlistService.IsInWishlistAsync(Product.Id);
        Recommendations = await _recommendationService.GetRecommendationsForProductAsync(Product.Id, 4);
        Reviews = await _reviewService.GetVisibleReviewsForProductAsync(Product.Id);
        AverageRating = Reviews.Any() ? Math.Round(Reviews.Average(r => r.Rating), 1) : 0;

        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        CanReview = await _reviewService.HasUserPurchasedProductAsync(userId, Product.Id);

        return Page();
    }

    public async Task<IActionResult> OnPostAddToCartAsync(int productId, string selectedSize, int quantity, string slug)
    {
        var (success, message) = await _cartService.AddToCartAsync(productId, selectedSize, Math.Max(1, quantity));
        if (success) SuccessMessage = message;
        else ErrorMessage = message;

        return RedirectToPage(new { slug });
    }

    public async Task<IActionResult> OnPostToggleWishlistAsync(int productId, string slug)
    {
        var (_, message) = await _wishlistService.ToggleWishlistAsync(productId);
        SuccessMessage = message;
        return RedirectToPage(new { slug });
    }

    public async Task<IActionResult> OnPostSubmitReviewAsync(int productId, int rating, string comment, string slug)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var authorName = User.Identity?.Name;

        var (success, message) = await _reviewService.SubmitReviewAsync(userId, authorName, productId, rating, comment);
        if (success) SuccessMessage = message;
        else ErrorMessage = message;

        return RedirectToPage(new { slug });
    }
}
