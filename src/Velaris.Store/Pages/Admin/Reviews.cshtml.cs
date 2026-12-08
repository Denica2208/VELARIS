using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;
using Velaris.Store.Services;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class ReviewsModel : PageModel
{
    private readonly VelarisDbContext _context;
    private readonly ReviewService _reviewService;

    public ReviewsModel(VelarisDbContext context, ReviewService reviewService)
    {
        _context = context;
        _reviewService = reviewService;
    }

    public List<ProductReview> Reviews { get; set; } = new();

    [TempData] public string? SuccessMessage { get; set; }
    [TempData] public string? ErrorMessage { get; set; }

    public async Task OnGetAsync()
    {
        Reviews = await _context.ProductReviews
            .Include(r => r.Product)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostToggleHideAsync(int reviewId)
    {
        var (ok, msg) = await _reviewService.ToggleHideReviewAsync(reviewId);
        if (ok) SuccessMessage = msg;
        else ErrorMessage = msg;
        return RedirectToPage();
    }
}
