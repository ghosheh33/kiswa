using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.StoreArea;

public class OrderModel(AppDb db, Lang L, Invoices invoices) : PageModel
{
    public Pledge? Pledge { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }

    Task<Pledge?> Load(int id) => db.Pledges.Include(p => p.Items).Include(p => p.Child).ThenInclude(c => c.Charity)
        .FirstOrDefaultAsync(p => p.Id == id && p.StoreId == User.Org() && p.Method == Method.Store);

    public async Task<IActionResult> OnGetAsync(int id) { Pledge = await Load(id); return Pledge is null ? NotFound() : Page(); }

    /// <summary>The store sends the reserved pieces to the charity, with its invoice.</summary>
    public async Task<IActionResult> OnPostSentAsync(int id, IFormFile? file, decimal? total)
    {
        Pledge = await Load(id);
        if (Pledge is null) return NotFound();
        var items = Pledge.Items.Where(i => i.Status == ItemStatus.Reserved).ToList();
        if (Pledge.CancelledAt is not null || items.Count == 0) { Error = L.T("لا توجد قطع محجوزة في هذا الطلب.", "This order has no held pieces."); return Page(); }
        if (total is null or <= 0 or > 100000) { Error = L.T("اكتب مجموع الفاتورة.", "Enter the invoice total."); return Page(); }
        var (name, error) = await invoices.SaveAsync(file, L);
        if (error is not null) { Error = error; return Page(); }

        (Pledge.InvoiceFile, Pledge.InvoiceBy, Pledge.InvoiceAt, Pledge.InvoiceTotal) = (name, "store", DateTime.UtcNow, total);
        Pledge.StoreSentAt = DateTime.UtcNow;
        foreach (var i in items) i.Status = ItemStatus.Sent;
        await db.SaveChangesAsync();
        Message = L.T($"سُجّل الإرسال. ستفحص {L.Name(Pledge.Child.Charity)} القطع عند الاستلام.", $"Marked as sent. {L.Name(Pledge.Child.Charity)} will check the pieces when they arrive.");
        return Page();
    }

    public async Task<IActionResult> OnGetInvoiceAsync(int id)
    {
        Pledge = await Load(id);
        var file = invoices.Open(Pledge?.InvoiceFile);
        return file is null ? NotFound() : PhysicalFile(file.Value.Path, file.Value.Mime);
    }
}
