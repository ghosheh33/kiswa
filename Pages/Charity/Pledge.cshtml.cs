using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class PledgeModel(AppDb db, Lang L, Invoices invoices) : PageModel
{
    public Pledge? Pledge { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }

    Task<Pledge?> Load(int id) => db.Pledges
        .Include(p => p.Items).Include(p => p.Store).Include(p => p.Inspections).ThenInclude(x => x.NeedItem)
        .Include(p => p.Child).ThenInclude(c => c.Items)
        .FirstOrDefaultAsync(p => p.Id == id && p.Child.CharityId == User.Org());

    /// <summary>Pieces the charity can check now. Money pledges wait until the money arrives.</summary>
    public static bool CanInspect(Pledge p, NeedItem i) =>
        p.CancelledAt == null && (i.Status is ItemStatus.Sent or ItemStatus.Funded or ItemStatus.Rejected
            || (i.Status == ItemStatus.Reserved && p.Method != Method.Money));

    public async Task<IActionResult> OnGetAsync(int id) { Pledge = await Load(id); return Pledge is null ? NotFound() : Page(); }

    public async Task<IActionResult> OnPostMoneyAsync(int id)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        if (Pledge.Method == Method.Money && Pledge.MoneyReceivedAt is null && Pledge.CancelledAt is null)
        {
            Pledge.MoneyReceivedAt = DateTime.UtcNow;
            foreach (var i in Pledge.Items.Where(i => i.Status == ItemStatus.Reserved)) i.Status = ItemStatus.Funded;
            await db.SaveChangesAsync();
            Message = L.T("سُجّل استلام المبلغ. اشترِ القطع ثم افحصها هنا.", "Money recorded as received. Buy the pieces, then check them here.");
        }
        return Page();
    }

    /// <summary>
    /// Records the check of one piece. It is accepted only when it is new, the right size and has an invoice;
    /// otherwise it is marked as not passing, with the reason, so the donor can exchange it.
    /// </summary>
    public async Task<IActionResult> OnPostInspectAsync(int id, int itemId, bool isNew, bool sizeOk, bool invoiceOk, string? reason)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        var item = Pledge.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null || !CanInspect(Pledge, item)) { Error = L.T("لا يمكن فحص هذه القطعة الآن.", "This piece can't be checked right now."); return Page(); }

        var passed = isNew && sizeOk && invoiceOk;
        if (!passed && string.IsNullOrWhiteSpace(reason))
        {
            var missing = new List<string>();
            if (!isNew) missing.Add(L.T("ليست جديدة", "not new"));
            if (!sizeOk) missing.Add(L.T("المقاس غير مطابق", "wrong size"));
            if (!invoiceOk) missing.Add(L.T("بلا فاتورة", "no invoice"));
            reason = string.Join(L.T("، ", ", "), missing);
        }
        db.Inspections.Add(new Inspection
        {
            NeedItemId = item.Id, PledgeId = Pledge.Id, IsNew = isNew, SizeMatches = sizeOk, HasInvoice = invoiceOk,
            Accepted = passed, Reason = passed ? null : reason!.Trim()[..Math.Min(reason.Trim().Length, 200)]
        });
        item.Status = passed ? ItemStatus.Accepted : ItemStatus.Rejected;
        item.AcceptedAt = passed ? DateTime.UtcNow : null;
        item.RejectReason = passed ? null : reason!.Trim()[..Math.Min(reason.Trim().Length, 200)];
        await db.SaveChangesAsync();
        Pledge = await Load(id);
        Message = passed
            ? (Pledge!.Child.Complete ? L.T($"قُبلت القطعة، واكتملت كسوة الطفل {Pledge.Child.Code}.", $"Piece accepted. {Pledge.Child.Code} is now fully clothed.") : L.T("قُبلت القطعة.", "Piece accepted."))
            : L.T("سُجّل أن القطعة لم تجتز الفحص، ويرى المتبرع السبب في صفحته.", "Recorded as not passing. The donor sees the reason on their page.");
        return Page();
    }

    /// <summary>Lets the charity attach its own purchase invoice, for money pledges.</summary>
    public async Task<IActionResult> OnPostInvoiceAsync(int id, IFormFile? file, decimal? total)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        var (name, error) = await invoices.SaveAsync(file, L);
        if (error is not null) { Error = error; return Page(); }
        (Pledge.InvoiceFile, Pledge.InvoiceBy, Pledge.InvoiceAt) = (name, "charity", DateTime.UtcNow);
        Pledge.InvoiceTotal = total is > 0 and < 100000 ? total : Pledge.InvoiceTotal;
        await db.SaveChangesAsync();
        Message = L.T("حُفظت الفاتورة.", "Invoice saved.");
        return Page();
    }

    public async Task<IActionResult> OnGetInvoiceAsync(int id)
    {
        Pledge = await Load(id);
        var file = invoices.Open(Pledge?.InvoiceFile);
        return file is null ? NotFound() : PhysicalFile(file.Value.Path, file.Value.Mime);
    }
}
