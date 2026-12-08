using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Velaris.Store.Data;
using Velaris.Store.Models;

namespace Velaris.Store.Pages.Admin;

[Authorize(Roles = "Admin")]
public class EmailsModel : PageModel
{
    private readonly VelarisDbContext _context;

    public EmailsModel(VelarisDbContext context)
    {
        _context = context;
    }

    public List<SentEmailLog> Emails { get; set; } = new();

    public async Task OnGetAsync()
    {
        Emails = await _context.SentEmails
            .OrderByDescending(e => e.SentAt)
            .Take(30)
            .ToListAsync();
    }
}
