using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class KidModel(AppDb db, Lang L) : PageModel
{
    public Child? Kid { get; set; }
    public bool Added { get; set; }
    public string? Error { get; set; }
    public string? Message { get; set; }
    /// <summary>All this charity's campaigns, for the history and for starting the next campaign's clothing.</summary>
    public List<Drive> Drives { get; set; } = new();

    async Task<Child?> Load(int id)
    {
        Drives = await db.Drives.Where(d => d.CharityId == User.Org()).OrderBy(d => d.StartsOn).ToListAsync();
        return await db.Children.Include(c => c.Items).ThenInclude(i => i.Pledge).Include(c => c.Drive)
            .FirstOrDefaultAsync(c => c.Id == id && c.CharityId == User.Org());
    }

    public async Task<IActionResult> OnGetAsync(int id, bool added = false, string? msg = null)
    {
        await Pledges.ReleaseExpiredAsync(db);
        Added = added;
        Message = msg switch
        {
            "info" => L.T("حُفظت معلومات الطفل.", "The child's details are saved."),
            "drive" => L.T("بدأت كسوة الحملة الجديدة. أضف قطعها، وبقيت كسوات الحملات السابقة في السجل.", "The new campaign's clothing has started. Add its pieces; earlier campaigns stay in the record."),
            _ => null
        };
        Kid = await Load(id);
        return Kid is null ? NotFound() : Page();
    }

    /// <summary>Height, weight and notes donors see; and the private note.</summary>
    public async Task<IActionResult> OnPostInfoAsync(int id, int? height, double? weight, string? publicNote, string? note)
    {
        Kid = await Load(id);
        if (Kid is null) return NotFound();
        Error = ChildInfo.Check(L, height, weight);
        if (Error is not null) return Page();
        Kid.HeightCm = height;
        Kid.WeightKg = weight;
        Kid.PublicNote = Pieces.Clean(publicNote, 200);
        Kid.PrivateNote = Pieces.Clean(note, 300);
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = "info" });
    }

    /// <summary>
    /// Starts the child's clothing for another campaign (open now or coming). The earlier campaign's pieces stay as history;
    /// its pieces nobody took on are removed so donors aren't asked for them any more.
    /// </summary>
    public async Task<IActionResult> OnPostDriveAsync(int id, int driveId, bool copy = false)
    {
        Kid = await Load(id);
        if (Kid is null) return NotFound();
        var drive = Drives.FirstOrDefault(d => d.Id == driveId && !d.Ended(Labels.Today()));
        if (drive is null || drive.Id == Kid.DriveId)
        {
            Error = L.T("اختر حملة مفتوحة أو قادمة غير الحالية.", "Choose an open or coming campaign other than the current one.");
            return Page();
        }
        var before = Kid.Current;
        db.Items.RemoveRange(before.Where(i => i.Status == ItemStatus.Available));
        Kid.DriveId = drive.Id;
        Kid.Campaign = drive.Kind;
        if (copy)
            foreach (var i in before)
                Kid.Items.Add(new NeedItem
                {
                    DriveId = drive.Id, Type = i.Type, CustomName = i.CustomName, Notes = i.Notes, Price = i.Price,
                    Size = Sizes.Suggest(i.Type, Kid.HeightCm) ?? Sizes.Next(i.Size)
                });
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = "drive" });
    }

    /// <summary>Every piece needs its own size, and an "other" piece needs a name.</summary>
    public async Task<IActionResult> OnPostAddItemAsync(int id, string type, string? customName, string? size, string? notes, int? price)
    {
        Kid = await Load(id);
        var t = Labels.Type(type);
        if (Kid is null || t is null) return NotFound();
        var name = Pieces.Clean(customName, 40);
        var s = Pieces.Clean(size, 20);
        if (type == Labels.Other && name is null) Error = L.T("اكتب اسم القطعة عند اختيار «أخرى».", "Write the piece's name when you choose Other.");
        else if (s is null) Error = L.T("اكتب مقاس القطعة.", "Enter the piece's size.");
        if (Error is not null) return Page();
        Kid.Items.Add(new NeedItem
        {
            DriveId = Kid.DriveId, Type = type, CustomName = type == Labels.Other ? name : null, Size = s!, Notes = Pieces.Clean(notes, 100),
            Price = price is > 0 and < 1000 ? price.Value : t.Price
        });
        await db.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    /// <summary>Only a piece nobody has taken on can be removed.</summary>
    public async Task<IActionResult> OnPostRemoveAsync(int id, int itemId)
    {
        Kid = await Load(id);
        var item = Kid?.Current.FirstOrDefault(i => i.Id == itemId && i.Status == ItemStatus.Available);
        if (item is not null) { db.Items.Remove(item); await db.SaveChangesAsync(); }
        return RedirectToPage(new { id });
    }

    /// <summary>Gives a held or rejected piece back to other donors, for example when a donor stops answering.</summary>
    public async Task<IActionResult> OnPostReleaseAsync(int id, int itemId)
    {
        Kid = await Load(id);
        var item = Kid?.Items.FirstOrDefault(i => i.Id == itemId && i.Status is ItemStatus.Reserved or ItemStatus.Rejected);
        if (item is not null) { item.Status = ItemStatus.Available; item.PledgeId = null; item.RejectReason = null; await db.SaveChangesAsync(); }
        return RedirectToPage(new { id });
    }
}
