using System.Security.Claims;
using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

/// <summary>Charities and stores sign in with their account code (C1, S1 ...) and password.</summary>
public class LoginModel(AppDb db) : PageModel
{
    public bool Error { get; set; }
    public string? ReturnUrl { get; set; }

    public void OnGet(string? returnUrl) => ReturnUrl = returnUrl;

    public async Task<IActionResult> OnPostAsync(string? code, string? password, string? returnUrl)
    {
        ReturnUrl = returnUrl;
        code = (code ?? "").Trim().ToUpperInvariant();
        password ??= "";
        string? role = null, name = null, nameEn = null; int id = 0;

        var charity = await db.Charities.FirstOrDefaultAsync(c => c.Code == code);
        if (charity is not null && Security.VerifyPin(password, charity.PasswordHash)) (role, id, name, nameEn) = (Accounts.Charity, charity.Id, charity.Name, charity.NameEn);
        var store = role is null ? await db.Stores.FirstOrDefaultAsync(s => s.Code == code) : null;
        if (store is not null && Security.VerifyPin(password, store.PasswordHash)) (role, id, name, nameEn) = (Accounts.Store, store.Id, store.Name, store.NameEn);

        if (role is null)
        {
            await Task.Delay(800); // slows down password guessing
            Error = true;
            return Page();
        }
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, name!), new Claim(ClaimTypes.Role, role), new Claim(Accounts.OrgId, id.ToString()), new Claim("name_en", nameEn ?? name!)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToPage(role == Accounts.Charity ? "/Charity/Index" : "/Store/Index");
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Index");
    }
}
