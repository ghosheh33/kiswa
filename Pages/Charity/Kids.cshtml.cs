using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class KidsModel(AppDb db, Lang L) : PageModel
{
    public List<Child> Kids { get; set; } = new();
    public string? Error { get; set; }

    public async Task OnGetAsync() =>
        Kids = await db.Children.Include(c => c.Items).Where(c => c.CharityId == User.Org()).OrderBy(c => c.Code).ToListAsync();

    /// <summary>Registers a child by code only, with the pieces needed. Every piece needs its own size, and "other" needs a name.</summary>
    public async Task<IActionResult> OnPostAddAsync(Gender gender, string? age, Campaign campaign, string? shirt, string? pants, string? shoe,
        string? note, List<string>? types, Dictionary<string, string?>? sizes, string? otherName)
    {
        types = (types ?? new()).Where(t => Labels.Type(t) is not null).Distinct().ToList();
        sizes ??= new();
        string? SizeOf(string key) => Pieces.Clean(sizes.GetValueOrDefault(key), 20);
        var noSize = types.Where(k => SizeOf(k) is null).Select(k => L.Type(k)).ToList();
        if (!Labels.AgeBands.Contains(age) || types.Count == 0)
            Error = L.T("اختر الفئة العمرية وقطعة واحدة على الأقل.", "Choose an age range and at least one piece.");
        else if (types.Contains(Labels.Other) && Pieces.Clean(otherName, 40) is null)
            Error = L.T("اكتب اسم القطعة في خانة «أخرى».", "Write the piece's name in the Other row.");
        else if (noSize.Count > 0)
            Error = L.T("اكتب مقاس كل قطعة: ", "Enter a size for every piece: ") + string.Join(L.T("، ", ", "), noSize);
        if (Error is not null)
        {
            await OnGetAsync();
            return Page();
        }
        var Clean = Pieces.Clean;
        var child = new Child
        {
            CharityId = User.Org(), Gender = gender, AgeBand = age!, Campaign = campaign,
            ShirtSize = Clean(shirt, 20), PantsSize = Clean(pants, 20), ShoeSize = Clean(shoe, 20), PrivateNote = Clean(note, 300),
            Code = await NextCode()
        };
        foreach (var key in types)
        {
            var t = Labels.Type(key)!;
            child.Items.Add(new NeedItem { Type = key, CustomName = key == Labels.Other ? Clean(otherName, 40) : null, Size = SizeOf(key)!, Price = t.Price });
        }
        db.Children.Add(child);
        await db.SaveChangesAsync();
        return RedirectToPage("/Charity/Kid", new { id = child.Id, added = true });
    }

    async Task<string> NextCode()
    {
        var codes = await db.Children.Select(c => c.Code).ToListAsync();
        var max = codes.Select(c => int.TryParse(c.Replace("K-", ""), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"K-{max + 1:D4}";
    }
}
