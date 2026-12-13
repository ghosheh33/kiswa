using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.AdminArea;

public class StoresModel(AppDb db, Lang L) : PageModel
{
    public List<Kiswa.Data.Store> Rows { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public string? Added { get; set; }
    [BindProperty] public string? Name { get; set; }
    [BindProperty] public string? NameEn { get; set; }
    [BindProperty] public string? Area { get; set; }
    [BindProperty] public string? Phone { get; set; }
    [BindProperty] public string? Password { get; set; }
    [BindProperty] public List<string> Sells { get; set; } = new();
    [BindProperty] public string? SellsOther { get; set; }

    public async Task OnGetAsync(string? added)
    {
        Added = added;
        Rows = await db.Stores.OrderBy(s => s.Id).ToListAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Errors = Orgs.Check(L, Name, Area, Password ?? "");
        if (!Pieces.IsPhone(Phone)) Errors.Add(L.T("اكتب رقم هاتف المتجر.", "Type the store's phone number."));
        var (sells, other, goodsError) = StoreGoods.Read(L, Sells, SellsOther);
        if (goodsError is not null) Errors.Add(goodsError);
        if (Errors.Any()) { await OnGetAsync(null); return Page(); }
        var code = Orgs.NextCode("S", await db.Stores.Select(s => s.Code).ToListAsync());
        db.Stores.Add(new Kiswa.Data.Store { Code = code, Name = Name!.Trim(), NameEn = string.IsNullOrWhiteSpace(NameEn) ? null : NameEn.Trim(), Area = Area!.Trim(), Phone = Phone!.Trim(), Sells = sells, SellsOther = other, PasswordHash = Security.HashPin(Password!) });
        await db.SaveChangesAsync();
        return RedirectToPage(new { added = code });
    }
}
