using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.StoreArea;

public class IndexModel(AppDb db, Lang L) : PageModel
{
    public List<Pledge> Open { get; set; } = new();
    public List<Pledge> Done { get; set; } = new();
    public string? FindError { get; set; }

    public async Task OnGetAsync()
    {
        await Pledges.ReleaseExpiredAsync(db);
        var all = await db.Pledges.Include(p => p.Items).Include(p => p.Child).ThenInclude(c => c.Charity)
            .Where(p => p.StoreId == User.Org() && p.Method == Method.Store && p.CancelledAt == null)
            .OrderBy(p => p.CreatedAt).ToListAsync();
        Open = all.Where(p => p.Items.Any(i => i.Status == ItemStatus.Reserved)).ToList();
        Done = all.Where(p => p.StoreSentAt != null).OrderByDescending(p => p.StoreSentAt).Take(20).ToList();
    }

    public async Task<IActionResult> OnPostFindAsync(string? code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (!code.StartsWith("KS-")) code = "KS-" + code;
        var p = await db.Pledges.FirstOrDefaultAsync(p => p.Code == code && p.StoreId == User.Org() && p.Method == Method.Store);
        if (p is not null) return RedirectToPage("/Store/Order", new { id = p.Id });
        await OnGetAsync();
        FindError = L.T("لا يوجد طلب بهذا الرمز لمتجرك.", "No order with this code for your store.");
        return Page();
    }
}
