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
        .Include(p => p.Child).ThenInclude(c => c.Charity)
        .Include(p => p.Child).ThenInclude(c => c.Drive)
        .FirstOrDefaultAsync(p => p.Id == id && p.Child.CharityId == User.Org());

    /// <summary>
    /// Pieces the charity can check now. Money pledges wait until the money arrives; store pledges wait until the store sends them.
    /// </summary>
    public static bool CanInspect(Pledge p, NeedItem i) =>
        p.CancelledAt == null && (i.Status is ItemStatus.Sent or ItemStatus.Funded or ItemStatus.Rejected
            || (i.Status == ItemStatus.Reserved && p.Method == Method.Self));

    static string Cut(string s) => s.Trim()[..Math.Min(s.Trim().Length, 200)];

    void Record(NeedItem item, bool isNew, bool sizeOk, bool invoiceOk, bool passed, string? reason)
    {
        db.Inspections.Add(new Inspection
        {
            NeedItemId = item.Id, PledgeId = Pledge!.Id, IsNew = isNew, SizeMatches = sizeOk, HasInvoice = invoiceOk,
            Accepted = passed, Reason = passed ? null : Cut(reason!)
        });
        item.Status = passed ? ItemStatus.Accepted : ItemStatus.Rejected;
        // The donor (or the store) gets a fresh hold to exchange it; if nothing comes, it goes back to donors.
        if (!passed) Pledge.ExpiresAt = Pledges.HoldUntil(Pledge.Child.Drive);
        item.AcceptedAt = passed ? DateTime.UtcNow : null;
        item.RejectReason = passed ? null : Cut(reason!);
    }

    string AcceptedMessage(int n) => Pledge!.Child.Complete
        ? L.T($"سُجّل الاستلام، واكتملت كسوة الطفل {Pledge.Child.Code}.", $"Received. {Pledge.Child.Code} is now fully clothed.")
        : n > 1 ? L.T($"سُجّل استلام {n} قطع.", $"{n} pieces received.") : L.T("قُبلت القطعة.", "Piece accepted.");

    /// <summary>
    /// A store order comes new, in the size ordered and with the store's invoice, so the charity only confirms it arrived:
    /// one piece, or every piece the store sent that is still waiting (a piece with a problem waits for its exchange).
    /// </summary>
    public async Task<IActionResult> OnPostReceiveAsync(int id, int? itemId)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        var items = Pledge.Method == Method.Store
            ? Pledge.Items.Where(i => CanInspect(Pledge, i) && (itemId is null ? i.Status == ItemStatus.Sent : i.Id == itemId)).ToList() : new();
        if (items.Count == 0) { Error = L.T("لا توجد قطع أرسلها المتجر لتأكيد استلامها.", "There are no pieces sent by the store to confirm."); return Page(); }
        foreach (var i in items) Record(i, true, true, true, true, null);
        await db.SaveChangesAsync();
        Pledge = await Load(id);
        Message = AcceptedMessage(items.Count);
        return Page();
    }

    /// <summary>When a store piece arrives damaged or wrong, the charity writes what happened, and the donor and the store see it.</summary>
    public async Task<IActionResult> OnPostProblemAsync(int id, int itemId, string? reason)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        var item = Pledge.Items.FirstOrDefault(i => i.Id == itemId);
        if (Pledge.Method != Method.Store || item is null || !CanInspect(Pledge, item)) { Error = L.T("لا يمكن تسجيل مشكلة لهذه القطعة الآن.", "You can't report a problem with this piece now."); return Page(); }
        if (string.IsNullOrWhiteSpace(reason)) { Error = L.T("اكتب ما المشكلة في القطعة.", "Write what's wrong with the piece."); return Page(); }
        Record(item, true, true, true, false, reason);
        await db.SaveChangesAsync();
        Pledge = await Load(id);
        Message = L.T("سُجّلت المشكلة، ويراها المتبرع والمتجر.", "Problem recorded. The donor and the store can see it.");
        return Page();
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        await Pledges.ReleaseExpiredAsync(db);
        Pledge = await Load(id);
        return Pledge is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostMoneyAsync(int id)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        if (Pledge.Method == Method.Money && Pledge.MoneyReceivedAt is null && Pledge.CancelledAt is null && !Pledge.Items.Any(i => i.Status == ItemStatus.Reserved))
        {
            // The hold ran out and the pieces went back to donors: this pledge has nothing left to pay for.
            Error = L.T("انتهى حجز هذه المساهمة وعادت قطعها متاحة، فلا شيء فيها يُدفع ثمنه. لا تستلم المبلغ؛ يمكن للمتبرع أن يختار القطع من جديد.",
                "This pledge's hold ran out and its pieces went back to donors, so there's nothing to pay for. Don't take the money; the donor can choose pieces again.");
            return Page();
        }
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
        if (item is null || Pledge.Method == Method.Store || !CanInspect(Pledge, item)) { Error = L.T("لا يمكن فحص هذه القطعة الآن.", "This piece can't be checked right now."); return Page(); }

        var passed = isNew && sizeOk && invoiceOk;
        if (!passed && string.IsNullOrWhiteSpace(reason))
        {
            var missing = new List<string>();
            if (!isNew) missing.Add(L.T("ليست جديدة", "not new"));
            if (!sizeOk) missing.Add(L.T("المقاس غير مطابق", "wrong size"));
            if (!invoiceOk) missing.Add(L.T("بلا فاتورة", "no invoice"));
            reason = string.Join(L.T("، ", ", "), missing);
        }
        Record(item, isNew, sizeOk, invoiceOk, passed, reason);
        await db.SaveChangesAsync();
        Pledge = await Load(id);
        Message = passed
            ? AcceptedMessage(1)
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
