using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.AdminArea;

public class CharitiesModel(AppDb db, Lang L) : PageModel
{
    public List<(Kiswa.Data.Charity Charity, int Kids)> Rows { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public string? Added { get; set; }
    [BindProperty] public string? Name { get; set; }
    [BindProperty] public string? NameEn { get; set; }
    [BindProperty] public string? Area { get; set; }
    [BindProperty] public string? Phone { get; set; }
    [BindProperty] public string? Password { get; set; }

    public async Task OnGetAsync(string? added)
    {
        Added = added;
        var kids = await db.Children.GroupBy(c => c.CharityId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        Rows = (await db.Charities.OrderBy(c => c.Id).ToListAsync()).Select(c => (c, kids.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Errors = Orgs.Check(L, Name, Area, Password ?? "");
        if (!Pieces.IsPhone(Phone)) Errors.Add(L.T("اكتب رقم هاتف الجمعية ليتواصل معها المتبرعون.", "Type the charity's phone number so donors can reach it."));
        if (Errors.Any()) { await OnGetAsync(null); return Page(); }
        var code = Orgs.NextCode("C", await db.Charities.Select(c => c.Code).ToListAsync());
        db.Charities.Add(new Kiswa.Data.Charity { Code = code, Name = Name!.Trim(), NameEn = string.IsNullOrWhiteSpace(NameEn) ? null : NameEn.Trim(), Area = Area!.Trim(), Phone = Phone!.Trim(), PasswordHash = Security.HashPin(Password!) });
        await db.SaveChangesAsync();
        return RedirectToPage(new { added = code });
    }
}
