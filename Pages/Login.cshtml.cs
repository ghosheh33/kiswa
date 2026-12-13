using System.Security.Claims;
using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

/// <summary>Charities and stores sign in with their account code (C1, S1 ...) and password; the platform admin with ADMIN.</summary>
public class LoginModel(AppDb db, IConfiguration config, LoginThrottle throttle) : PageModel
{
    public bool Error { get; set; }
    /// <summary>The code and password were right, but the admin stopped the account.</summary>
    public bool Stopped { get; set; }
    /// <summary>Too many wrong passwords for this code: try again later.</summary>
    public bool Locked { get; set; }
    public string? ReturnUrl { get; set; }

    public void OnGet(string? returnUrl) => ReturnUrl = returnUrl;

    public async Task<IActionResult> OnPostAsync(string? code, string? password, string? returnUrl)
    {
        ReturnUrl = returnUrl;
        code = (code ?? "").Trim().ToUpperInvariant();
        password ??= "";
        string? role = null, name = null, nameEn = null; int id = 0;
        if (!throttle.TryAttempt(code))
        {
            Locked = true;
            return Page();
        }

        // The admin password comes from AdminPassword, or the demo password when that isn't set.
        var adminPw = config["AdminPassword"] ?? config["DemoPassword"];
        if (code == Accounts.AdminCode && !string.IsNullOrEmpty(adminPw) && FixedEquals(password, adminPw))
            (role, id, name, nameEn) = (Accounts.Admin, 0, "إدارة المنصة", "Platform admin");

        var charity = role is not null ? null : await db.Charities.FirstOrDefaultAsync(c => c.Code == code);
        if (charity is not null && Security.VerifyPin(password, charity.PasswordHash))
        {
            if (charity.Active) (role, id, name, nameEn) = (Accounts.Charity, charity.Id, charity.Name, charity.NameEn); else Stopped = true;
        }
        var store = role is null && !Stopped ? await db.Stores.FirstOrDefaultAsync(s => s.Code == code) : null;
        if (store is not null && Security.VerifyPin(password, store.PasswordHash))
        {
            if (store.Active) (role, id, name, nameEn) = (Accounts.Store, store.Id, store.Name, store.NameEn); else Stopped = true;
        }
        if (Stopped) { throttle.Succeeded(code); return Page(); }

        if (role is null)
        {
            await Task.Delay(800); // slows down password guessing
            Error = true;
            return Page();
        }
        throttle.Succeeded(code);
        var stamp = Accounts.StampOf(role == Accounts.Charity ? charity!.PasswordHash : role == Accounts.Store ? store!.PasswordHash : null);
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, name!), new Claim(ClaimTypes.Role, role), new Claim(Accounts.OrgId, id.ToString()), new Claim("name_en", nameEn ?? name!),
            new Claim(Accounts.Stamp, stamp)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToPage(role switch { Accounts.Charity => "/Charity/Index", Accounts.Admin => "/Admin/Index", _ => "/Store/Index" });
    }

    static bool FixedEquals(string a, string b) =>
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(a), System.Text.Encoding.UTF8.GetBytes(b));

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Index");
    }
}
