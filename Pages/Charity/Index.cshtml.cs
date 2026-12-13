using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class IndexModel(AppDb db, Lang L) : PageModel
{
    public int Kids, Complete, Needed, Held;
    public List<Pledge> ToCheck { get; set; } = new();
    public List<Pledge> MoneyToCollect { get; set; } = new();
    public List<NeedItem> Rejected { get; set; } = new();
    /// <summary>Pledges still holding pieces nobody started on, whose deadline is close: remind these donors.</summary>
    public List<Pledge> DueSoon { get; set; } = new();
    /// <summary>The open campaign, to show how many days are left.</summary>
    public Drive? OpenDrive { get; set; }
    /// <summary>A hold ending within this many days counts as close.</summary>
    public const int SoonDays = 3;
    public string? FindError { get; set; }

    public async Task OnGetAsync()
    {
        await Pledges.ReleaseExpiredAsync(db);
        var org = User.Org();
        var kids = await db.Children.Include(c => c.Items).Where(c => c.CharityId == org).ToListAsync();
        Kids = kids.Count;
        Complete = kids.Count(k => k.Complete);
        Needed = kids.Sum(k => k.OpenCount);
        Held = kids.Sum(k => k.Items.Count(i => i.Status is ItemStatus.Reserved or ItemStatus.Funded or ItemStatus.Sent));

        var today = Labels.Today();
        OpenDrive = await db.Drives.FirstOrDefaultAsync(d => d.CharityId == org && d.StartsOn <= today && d.EndsOn >= today);

        var pledges = await db.Pledges.Include(p => p.Items).Include(p => p.Child).Include(p => p.Store)
            .Where(p => p.Child.CharityId == org && p.CancelledAt == null).OrderBy(p => p.CreatedAt).ToListAsync();
        // Waiting for a check: sent by a store, paid for, or a donor who uploaded an invoice.
        ToCheck = pledges.Where(p => p.Items.Any(i => i.Status is ItemStatus.Sent or ItemStatus.Funded)
            || (p.Method == Method.Self && p.InvoiceFile != null && p.Items.Any(i => i.Status == ItemStatus.Reserved))).ToList();
        var soon = DateTime.UtcNow.AddDays(SoonDays);
        DueSoon = pledges.Where(p => Reminders.Due(p) && p.ExpiresAt <= soon).OrderBy(p => p.ExpiresAt).ToList();
        MoneyToCollect = pledges.Where(p => p.Method == Method.Money && p.MoneyReceivedAt == null && p.Items.Any(i => i.Status == ItemStatus.Reserved)).ToList();
        Rejected = await db.Items.Include(i => i.Child).Include(i => i.Pledge)
            .Where(i => i.Child.CharityId == org && i.Status == ItemStatus.Rejected).ToListAsync();
    }

    /// <summary>Find a pledge by the code a donor or store shows at the door.</summary>
    public async Task<IActionResult> OnPostFindAsync(string? code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (!code.StartsWith("KS-")) code = "KS-" + code;
        var p = await db.Pledges.Include(p => p.Child).FirstOrDefaultAsync(p => p.Code == code && p.Child.CharityId == User.Org());
        if (p is not null) return RedirectToPage("/Charity/Pledge", new { id = p.Id });
        await OnGetAsync();
        FindError = L.T("لا توجد مساهمة بهذا الرمز لأطفال جمعيتك.", "No pledge with this code for your charity's children.");
        return Page();
    }
}
