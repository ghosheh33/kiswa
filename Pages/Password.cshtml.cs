using System.Security.Claims;
using Kiswa.Data;
using Kiswa.Pages.AdminArea;
using Kiswa.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

/// <summary>A charity or store changes its own password. The admin's comes from the server settings.</summary>
[Authorize(Roles = Accounts.Charity + "," + Accounts.Store)]
public class PasswordModel(AppDb db, Lang L) : PageModel
{
    public string? Error { get; set; }
    public bool Saved { get; set; }

    public void OnGet(bool saved = false) => Saved = saved;

    public async Task<IActionResult> OnPostAsync(string? current, string? password, string? repeat)
    {
        var id = User.Org();
        var charity = User.IsInRole(Accounts.Charity) ? await db.Charities.FindAsync(id) : null;
        var store = charity is null ? await db.Stores.FindAsync(id) : null;
        var hash = charity?.PasswordHash ?? store?.PasswordHash;
        if (hash is null) return Forbid();
        if (!Security.VerifyPin(current ?? "", hash)) { await Task.Delay(800); Error = L.T("كلمة المرور الحالية غير صحيحة.", "The current password is wrong."); }
        else if ((password ?? "").Length < Orgs.MinPassword) Error = L.T($"كلمة المرور الجديدة {Orgs.MinPassword} أحرف على الأقل.", $"The new password needs at least {Orgs.MinPassword} characters.");
        else if (password != repeat) Error = L.T("الكلمتان الجديدتان غير متطابقتين.", "The two new passwords don't match.");
        if (Error is not null) return Page();

        var newHash = Security.HashPin(password!);
        if (charity is not null) charity.PasswordHash = newHash; else store!.PasswordHash = newHash;
        await db.SaveChangesAsync();
        // Sign in again with the new stamp, so this session stays and every other one ends.
        var claims = User.Claims.Where(c => c.Type != Accounts.Stamp).Append(new Claim(Accounts.Stamp, Accounts.StampOf(newHash)));
        await HttpContext.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        return RedirectToPage(new { saved = true });
    }
}
