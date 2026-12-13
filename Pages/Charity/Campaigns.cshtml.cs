using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

/// <summary>
/// The charity's campaigns, each with a first and last day. Two campaigns of one charity never overlap,
/// and donors must deliver before their campaign ends.
/// </summary>
public class CampaignsModel(AppDb db, Lang L) : PageModel
{
    public List<Drive> Drives { get; set; } = new();
    public Dictionary<int, int> Kids { get; set; } = new();
    public string? Error { get; set; }
    public string? Message { get; set; }
    public string? Phone { get; set; }

    async Task Load()
    {
        var org = User.Org();
        Drives = await db.Drives.Where(d => d.CharityId == org).OrderBy(d => d.StartsOn).ToListAsync();
        Kids = await db.Children.Where(c => c.CharityId == org && c.DriveId != null)
            .GroupBy(c => c.DriveId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        Phone = (await db.Charities.FindAsync(org))?.Phone;
    }

    public async Task OnGetAsync(string? msg)
    {
        await Load();
        Message = msg switch
        {
            "added" => L.T("أُضيفت الحملة.", "The campaign is added."),
            "saved" => L.T("حُفظت مواعيد الحملة.", "The campaign's dates are saved."),
            "removed" => L.T("حُذفت الحملة.", "The campaign is removed."),
            "phone" => L.T("حُفظ رقم الجمعية، وصار يظهر للمتبرعين.", "The charity's number is saved and now shown to donors."),
            _ => null
        };
    }

    /// <summary>Checks the dates; returns an error, or null when they're fine and overlap no other campaign of this charity.</summary>
    async Task<string?> Check(DateOnly? from, DateOnly? to, int? except)
    {
        if (from is null || to is null) return L.T("اختر تاريخ البداية والنهاية.", "Choose the first and last day.");
        if (to < from) return L.T("تاريخ النهاية قبل تاريخ البداية.", "The last day is before the first day.");
        if (to.Value.DayNumber - from.Value.DayNumber > 366) return L.T("الحملة أطول من سنة.", "The campaign is longer than a year.");
        var org = User.Org();
        var others = await db.Drives.Where(d => d.CharityId == org && d.Id != except).ToListAsync();
        var clash = others.FirstOrDefault(d => d.Overlaps(from.Value, to.Value));
        return clash is null ? null : L.T($"هذه المواعيد تتقاطع مع {L.Drive(clash)}. لا يمكن أن تتقاطع حملتان.",
            $"These dates overlap {L.Drive(clash)}. Two campaigns can't overlap.");
    }

    public async Task<IActionResult> OnPostAddAsync(Campaign kind, DateOnly? startsOn, DateOnly? endsOn)
    {
        if (!Enum.IsDefined(kind)) return BadRequest();
        Error = await Check(startsOn, endsOn, null);
        if (Error is null && endsOn < Labels.Today()) Error = L.T("هذه الحملة انتهت قبل اليوم.", "This campaign ended before today.");
        if (Error is not null) { await Load(); return Page(); }
        db.Drives.Add(new Drive { CharityId = User.Org(), Kind = kind, StartsOn = startsOn!.Value, EndsOn = endsOn!.Value });
        await db.SaveChangesAsync();
        return RedirectToPage(new { msg = "added" });
    }

    /// <summary>Changes a campaign's dates. Holds that would now run past its end are cut to its last day.</summary>
    public async Task<IActionResult> OnPostSaveAsync(int id, DateOnly? startsOn, DateOnly? endsOn)
    {
        var drive = await db.Drives.FirstOrDefaultAsync(d => d.Id == id && d.CharityId == User.Org());
        if (drive is null) return NotFound();
        Error = await Check(startsOn, endsOn, id);
        if (Error is not null) { await Load(); return Page(); }
        drive.StartsOn = startsOn!.Value;
        drive.EndsOn = endsOn!.Value;
        var deadline = drive.Deadline;
        var late = await db.Pledges.Where(p => p.Child.DriveId == id && p.CancelledAt == null && p.ExpiresAt > deadline).ToListAsync();
        foreach (var p in late) p.ExpiresAt = deadline;
        await db.SaveChangesAsync();
        return RedirectToPage(new { msg = "saved" });
    }

    /// <summary>Only a campaign with no children and no pieces can be removed.</summary>
    public async Task<IActionResult> OnPostRemoveAsync(int id)
    {
        var drive = await db.Drives.FirstOrDefaultAsync(d => d.Id == id && d.CharityId == User.Org());
        if (drive is null) return NotFound();
        if (await db.Children.AnyAsync(c => c.DriveId == id) || await db.Items.AnyAsync(i => i.DriveId == id))
        {
            Error = L.T("لا يمكن حذف حملة فيها أطفال.", "A campaign with children can't be removed.");
            await Load();
            return Page();
        }
        db.Drives.Remove(drive);
        await db.SaveChangesAsync();
        return RedirectToPage(new { msg = "removed" });
    }

    /// <summary>The number donors see to reach the charity.</summary>
    public async Task<IActionResult> OnPostPhoneAsync(string? phone)
    {
        var p = Pieces.Clean(phone, 20);
        if (p is not null && !Pieces.IsPhone(p))
        {
            Error = L.T("اكتب رقم هاتف صحيحاً.", "Write a valid phone number.");
            await Load();
            return Page();
        }
        var charity = await db.Charities.FindAsync(User.Org());
        charity!.Phone = p;
        await db.SaveChangesAsync();
        return RedirectToPage(new { msg = "phone" });
    }
}
