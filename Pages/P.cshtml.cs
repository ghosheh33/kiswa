using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

/// <summary>The donor's private tracking page. The link is the donor's key, so it shows only their own pledge.</summary>
public class PModel(AppDb db, Lang L, Invoices invoices) : PageModel
{
    public Pledge? Pledge { get; set; }
    public bool Fresh { get; set; }
    public int Missed { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }

    Task<Pledge?> Load(string token) => db.Pledges
        .Include(p => p.Items).Include(p => p.Store).Include(p => p.Inspections)
        .Include(p => p.Child).ThenInclude(c => c.Charity)
        .Include(p => p.Child).ThenInclude(c => c.Items)
        .Include(p => p.Child).ThenInclude(c => c.Drive)
        .FirstOrDefaultAsync(p => p.Token == token);

    public async Task OnGetAsync(string token, bool fresh = false, int missed = 0)
    {
        await Pledges.ReleaseExpiredAsync(db);
        (Fresh, Missed) = (fresh, missed);
        Pledge = await Load(token);
        if (Pledge is null) Response.StatusCode = StatusCodes.Status404NotFound;
    }

    public async Task<IActionResult> OnPostInvoiceAsync(string token, IFormFile? file, decimal? total)
    {
        Pledge = await Load(token);
        if (Pledge is null || Pledge.Method != Method.Self || Pledge.CancelledAt is not null) return Page();
        var (name, error) = await invoices.SaveAsync(file, L);
        if (error is not null) { Error = error; return Page(); }
        Pledge.InvoiceFile = name;
        Pledge.InvoiceBy = "donor";
        Pledge.InvoiceTotal = total is > 0 and < 100000 ? total : null;
        Pledge.InvoiceAt = DateTime.UtcNow;
        // Uploading the invoice shows the donor is moving, so the hold is extended.
        Pledge.ExpiresAt = Pledges.HoldUntil(Pledge.Child.Drive);
        await db.SaveChangesAsync();
        Message = L.T("وصلت الفاتورة إلى الجمعية. سلّمها القطع مع رمزك.", "The charity has your invoice. Hand in the pieces with your code.");
        return Page();
    }

    public async Task<IActionResult> OnPostCancelAsync(string token)
    {
        Pledge = await Load(token);
        if (Pledge is null || Pledge.CancelledAt is not null) return Page();
        // Only pieces nobody has acted on yet go back to other donors.
        var freed = Pledge.Items.Where(i => i.Status == ItemStatus.Reserved).ToList();
        foreach (var i in freed) { i.Status = ItemStatus.Available; i.PledgeId = null; }
        if (Pledge.Items.All(i => i.Status == ItemStatus.Available || i.PledgeId == null)) Pledge.CancelledAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        Pledge = await Load(token);
        Message = L.T("ألغينا حجز القطع التي لم يبدأ العمل عليها، وعادت متاحة لغيرك.", "We released the pieces nobody had started on, and they're open for others again.");
        return Page();
    }
}
