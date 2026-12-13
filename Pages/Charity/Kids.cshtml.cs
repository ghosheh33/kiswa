using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class KidsModel(AppDb db, Lang L) : PageModel
{
    public List<Child> Kids { get; set; } = new();
    /// <summary>Campaigns a child can still be registered in: open now or coming.</summary>
    public List<Drive> Drives { get; set; } = new();
    /// <summary>Every campaign of this charity, for the list's filter.</summary>
    public List<Drive> AllDrives { get; set; } = new();
    public string? Error { get; set; }
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public int? Drive { get; set; }
    /// <summary>"open" for children still missing pieces, "complete" for fully clothed ones, empty for all.</summary>
    [BindProperty(SupportsGet = true)] public string? State { get; set; }
    public int Total { get; set; }

    public async Task OnGetAsync()
    {
        var q = db.Children.Include(c => c.Items).Include(c => c.Drive).Where(c => c.CharityId == User.Org());
        Total = await q.CountAsync();
        if (Drive is not null) q = q.Where(c => c.DriveId == Drive);
        var text = Q?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            // A bare number finds the code: 9 finds K-0009.
            var code = int.TryParse(text.ToUpperInvariant().Replace("K-", ""), out var n) ? $"K-{n:D4}" : null;
            q = q.Where(c => c.Code == code || c.Code.Contains(text.ToUpper()) || (c.PrivateNote != null && c.PrivateNote.Contains(text)) || (c.PublicNote != null && c.PublicNote.Contains(text)));
        }
        var list = await q.OrderBy(c => c.Code).ToListAsync();
        Kids = State switch { "open" => list.Where(k => !k.Complete).ToList(), "complete" => list.Where(k => k.Complete).ToList(), _ => list };
        var today = Labels.Today();
        AllDrives = await db.Drives.Where(d => d.CharityId == User.Org()).OrderByDescending(d => d.StartsOn).ToListAsync();
        Drives = AllDrives.Where(d => d.EndsOn >= today).OrderBy(d => d.StartsOn).ToList();
    }

    /// <summary>Registers a child by code only, with the pieces needed. Every piece needs its own size, and "other" needs a name.</summary>
    public async Task<IActionResult> OnPostAddAsync(Gender gender, string? age, int? driveId, string? note, List<string>? types, Dictionary<string, string?>? sizes, string? otherName,
        int? height, double? weight, string? publicNote)
    {
        var today = Labels.Today();
        var drive = await db.Drives.FirstOrDefaultAsync(d => d.Id == driveId && d.CharityId == User.Org() && d.EndsOn >= today);
        types = (types ?? new()).Where(t => Labels.Type(t) is not null).Distinct().ToList();
        sizes ??= new();
        string? SizeOf(string key) => Pieces.Clean(sizes.GetValueOrDefault(key), 20);
        var noSize = types.Where(k => SizeOf(k) is null).Select(k => L.Type(k)).ToList();
        if (drive is null)
            Error = L.T("اختر حملة مفتوحة أو قادمة. أضف حملة من صفحة «الحملات» إن لم توجد.", "Choose an open or coming campaign. Add one on the Campaigns page if there's none.");
        else if (!Labels.AgeBands.Contains(age) || types.Count == 0)
            Error = L.T("اختر الفئة العمرية وقطعة واحدة على الأقل.", "Choose an age range and at least one piece.");
        else if (types.Contains(Labels.Other) && Pieces.Clean(otherName, 40) is null)
            Error = L.T("اكتب اسم القطعة في خانة «أخرى».", "Write the piece's name in the Other row.");
        else if (noSize.Count > 0)
            Error = L.T("اكتب مقاس كل قطعة: ", "Enter a size for every piece: ") + string.Join(L.T("، ", ", "), noSize);
        else
            Error = ChildInfo.Check(L, height, weight);
        if (Error is not null)
        {
            await OnGetAsync();
            return Page();
        }
        var Clean = Pieces.Clean;
        var child = new Child
        {
            CharityId = User.Org(), Gender = gender, AgeBand = age!, DriveId = drive!.Id, Campaign = drive.Kind,
            HeightCm = height, WeightKg = weight, PublicNote = Clean(publicNote, 200),
            PrivateNote = Clean(note, 300),
            Code = await NextCode()
        };
        foreach (var key in types)
        {
            var t = Labels.Type(key)!;
            child.Items.Add(new NeedItem { DriveId = drive.Id, Type = key, CustomName = key == Labels.Other ? Clean(otherName, 40) : null, Size = SizeOf(key)!, Price = t.Price });
        }
        db.Children.Add(child);
        // Two charities registering at the same moment can pick the same next code; the unique index refuses the second, so take the next one.
        for (var tries = 1; ; tries++)
        {
            try { await db.SaveChangesAsync(); break; }
            catch (DbUpdateException) when (tries < 5) { child.Code = await NextCode(); }
        }
        return RedirectToPage("/Charity/Kid", new { id = child.Id, added = true });
    }

    async Task<string> NextCode()
    {
        var codes = await db.Children.Select(c => c.Code).ToListAsync();
        var max = codes.Select(c => int.TryParse(c.Replace("K-", ""), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"K-{max + 1:D4}";
    }
}
