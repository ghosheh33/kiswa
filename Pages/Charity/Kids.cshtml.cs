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

    /// <summary>Registers a child by code only, with sizes and the pieces needed. Sizes fill in each piece by default.</summary>
    public async Task<IActionResult> OnPostAddAsync(Gender gender, string? age, Campaign campaign, string? shirt, string? pants, string? shoe,
        string? note, List<string>? types)
    {
        types = (types ?? new()).Where(t => Labels.Type(t) is not null).Distinct().ToList();
        if (!Labels.AgeBands.Contains(age) || types.Count == 0)
        {
            Error = L.T("اختر الفئة العمرية وقطعة واحدة على الأقل.", "Choose an age range and at least one piece.");
            await OnGetAsync();
            return Page();
        }
        string? Clean(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim()[..Math.Min(s.Trim().Length, max)];
        var child = new Child
        {
            CharityId = User.Org(), Gender = gender, AgeBand = age!, Campaign = campaign,
            ShirtSize = Clean(shirt, 20), PantsSize = Clean(pants, 20), ShoeSize = Clean(shoe, 20), PrivateNote = Clean(note, 300),
            Code = await NextCode()
        };
        foreach (var key in types)
        {
            var t = Labels.Type(key)!;
            var size = t.SizeFrom switch { "pants" => child.PantsSize, "shoe" => child.ShoeSize, _ => child.ShirtSize };
            child.Items.Add(new NeedItem { Type = key, Size = size ?? "-", Price = t.Price });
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
