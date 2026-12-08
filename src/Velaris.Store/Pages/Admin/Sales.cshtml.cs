using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Velaris.Store.Services;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class SalesModel : PageModel
{
    private readonly SalesAnalyticsService _analyticsService;

    public SalesModel(SalesAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    public SalesReportDto Report { get; set; } = null!;
    public string StartDateInput { get; set; } = string.Empty;
    public string EndDateInput { get; set; } = string.Empty;

    public async Task OnGetAsync(DateTime? startDate, DateTime? endDate, int? days)
    {
        DateTime end = endDate?.Date ?? DateTime.UtcNow.Date;
        DateTime start;

        if (startDate.HasValue)
        {
            start = startDate.Value.Date;
        }
        else
        {
            int rangeDays = days.HasValue ? Math.Clamp(days.Value, 1, 90) : 14;
            start = end.AddDays(-(rangeDays - 1));
        }

        if (start > end) (start, end) = (end, start);

        StartDateInput = start.ToString("yyyy-MM-dd");
        EndDateInput = end.ToString("yyyy-MM-dd");
        Report = await _analyticsService.GetSalesReportAsync(start, end);
    }
}
