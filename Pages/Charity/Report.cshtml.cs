using System.Text;
using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

/// <summary>
/// One campaign's results for the charity: children clothed, pieces received, and what's still out,
/// with the donors to follow up. Printable, and exported as a CSV file that Excel opens.
/// </summary>
public class ReportModel(AppDb db, Lang L) : PageModel
{
    public List<Drive> Drives { get; set; } = new();
    public Drive? Drive { get; set; }
    public List<NeedItem> Items { get; set; } = new();
    public record KidRow(Child Child, List<NeedItem> Items)
    {
        public int Accepted => Items.Count(i => i.Status == ItemStatus.Accepted);
        public bool Complete => Items.Count > 0 && Accepted == Items.Count;
    }
    public List<KidRow> Kids { get; set; } = new();
    /// <summary>Pledges of this campaign with pieces not yet accepted.</summary>
    public List<Pledge> Open { get; set; } = new();

    async Task Load(int? drive)
    {
        await Pledges.ReleaseExpiredAsync(db);
        var org = User.Org();
        Drives = await db.Drives.Where(d => d.CharityId == org).OrderByDescending(d => d.StartsOn).ToListAsync();
        var today = Labels.Today();
        Drive = Drives.FirstOrDefault(d => d.Id == drive)
            ?? Drives.FirstOrDefault(d => d.IsOpen(today)) ?? Drives.FirstOrDefault(d => d.Ended(today)) ?? Drives.FirstOrDefault();
        if (Drive is null) return;
        Items = await db.Items.Include(i => i.Child).Include(i => i.Pledge).ThenInclude(p => p!.Store)
            .Where(i => i.DriveId == Drive.Id && i.Child.CharityId == org).ToListAsync();
        Kids = Items.GroupBy(i => i.Child).Select(g => new KidRow(g.Key, g.ToList())).OrderBy(k => k.Complete).ThenBy(k => k.Child.Code).ToList();
        Open = Items.Where(i => i.Pledge is not null && i.Pledge.CancelledAt is null && i.Status != ItemStatus.Accepted)
            .Select(i => i.Pledge!).Distinct().OrderBy(p => p.ExpiresAt).ToList();
    }

    public async Task<IActionResult> OnGetAsync(int? drive) { await Load(drive); return Page(); }

    /// <summary>One row per piece. The byte-order mark lets Excel read the Arabic.</summary>
    public async Task<IActionResult> OnGetCsvAsync(int? drive)
    {
        await Load(drive);
        if (Drive is null) return NotFound();
        var sb = new StringBuilder();
        string Cell(string? s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
        void Row(params string?[] cells) => sb.Append(string.Join(",", cells.Select(Cell))).Append("\r\n");
        Row(L.T("الطفل", "Child"), L.T("ولد أو بنت", "Boy or girl"), L.T("العمر", "Age"), L.T("القطعة", "Piece"), L.T("المقاس", "Size"),
            L.T("السعر التقريبي", "Est. price"), L.T("الحالة", "Status"), L.T("المساهمة", "Pledge"), L.T("الطريقة", "Method"),
            L.T("المتبرع", "Donor"), L.T("هاتف المتبرع", "Donor phone"), L.T("المتجر", "Store"), L.T("الحجز حتى", "Held until"));
        foreach (var k in Kids)
            foreach (var i in k.Items)
            {
                var p = i.Pledge;
                Row(k.Child.Code, L.Gender(k.Child.Gender), k.Child.AgeBand, L.Item(i), i.Size, i.Price.ToString(), L.Status(i.Status),
                    p?.Code, p is null ? null : L.Method(p.Method), p?.DonorName, p?.DonorPhone, p?.Store is null ? null : L.Name(p.Store),
                    p is null || i.Status == ItemStatus.Accepted ? null : Labels.Time(p.ExpiresAt));
            }
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"kiswa-{Drive.Kind.ToString().ToLowerInvariant()}-{Labels.Date(Drive.StartsOn)}.csv");
    }
}
