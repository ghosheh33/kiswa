using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Kiswa.Pages.AdminArea;

/// <summary>The admin edits a store's details and what it sells, stops or restarts it, and sets a new password when it's forgotten.</summary>
public class EditStoreModel(AppDb db, Lang L) : PageModel
{
    public Kiswa.Data.Store? Org { get; set; }
    public List<string> Errors { get; set; } = new();
    public string? Message { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, string? msg)
    {
        Org = await db.Stores.FindAsync(id);
        Message = Orgs.Message(L, msg);
        return Org is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, string? name, string? nameEn, string? area, string? phone, List<string>? sells, string? sellsOther)
    {
        Org = await db.Stores.FindAsync(id);
        if (Org is null) return NotFound();
        Errors = Orgs.Check(L, name, area, null);
        if (!Pieces.IsPhone(phone)) Errors.Add(L.T("اكتب رقم هاتف المتجر.", "Type the store's phone number."));
        var (s, other, goodsError) = StoreGoods.Read(L, sells, sellsOther);
        if (goodsError is not null) Errors.Add(goodsError);
        if (Errors.Any()) return Page();
        Org.Name = name!.Trim(); Org.NameEn = Pieces.Clean(nameEn, 120); Org.Area = area!.Trim(); Org.Phone = phone!.Trim();
        Org.Sells = s; Org.SellsOther = other;
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = "saved" });
    }

    public async Task<IActionResult> OnPostActiveAsync(int id, bool active)
    {
        Org = await db.Stores.FindAsync(id);
        if (Org is null) return NotFound();
        Org.Active = active;
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = active ? "on" : "off" });
    }

    public async Task<IActionResult> OnPostPasswordAsync(int id, string? password)
    {
        Org = await db.Stores.FindAsync(id);
        if (Org is null) return NotFound();
        if (Orgs.PasswordError(L, password) is { } e) { Errors.Add(e); return Page(); }
        Org.PasswordHash = Security.HashPin(password!);
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = "password" });
    }
}
