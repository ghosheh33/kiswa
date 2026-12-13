using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Kiswa.Pages.AdminArea;

/// <summary>The admin edits a charity's details, stops or restarts it, and sets a new password when it's forgotten.</summary>
public class EditCharityModel(AppDb db, Lang L) : PageModel
{
    public Kiswa.Data.Charity? Org { get; set; }
    public List<string> Errors { get; set; } = new();
    public string? Message { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, string? msg)
    {
        Org = await db.Charities.FindAsync(id);
        Message = Orgs.Message(L, msg);
        return Org is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, string? name, string? nameEn, string? area, string? phone)
    {
        Org = await db.Charities.FindAsync(id);
        if (Org is null) return NotFound();
        Errors = Orgs.Check(L, name, area, null);
        if (!Pieces.IsPhone(phone)) Errors.Add(L.T("اكتب رقم هاتف الجمعية ليتواصل معها المتبرعون.", "Type the charity's phone number so donors can reach it."));
        if (Errors.Any()) return Page();
        Org.Name = name!.Trim(); Org.NameEn = Pieces.Clean(nameEn, 120); Org.Area = area!.Trim(); Org.Phone = phone!.Trim();
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = "saved" });
    }

    public async Task<IActionResult> OnPostActiveAsync(int id, bool active)
    {
        Org = await db.Charities.FindAsync(id);
        if (Org is null) return NotFound();
        Org.Active = active;
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = active ? "on" : "off" });
    }

    public async Task<IActionResult> OnPostPasswordAsync(int id, string? password)
    {
        Org = await db.Charities.FindAsync(id);
        if (Org is null) return NotFound();
        if (Orgs.PasswordError(L, password) is { } e) { Errors.Add(e); return Page(); }
        Org.PasswordHash = Security.HashPin(password!);
        await db.SaveChangesAsync();
        return RedirectToPage(new { id, msg = "password" });
    }
}
