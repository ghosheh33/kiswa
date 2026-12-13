using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Services;

/// <summary>Charities and stores sign in with their account code and password. The claims say which one they are.</summary>
public static class Accounts
{
    public const string Charity = "charity";
    public const string Store = "store";
    /// <summary>Platform admin: sees every charity, store and pledge, read-only.</summary>
    public const string Admin = "admin";
    public const string AdminCode = "ADMIN";
    public const string OrgId = "org_id";

    public static int Org(this ClaimsPrincipal user) => int.TryParse(user.FindFirstValue(OrgId), out var id) ? id : 0;

    /// <summary>
    /// Signs out a charity or store that the admin stopped, or whose password was changed, while it was signed in.
    /// The cookie carries a stamp of the password hash; it must still match.
    /// </summary>
    public static async Task Validate(Microsoft.AspNetCore.Authentication.Cookies.CookieValidatePrincipalContext ctx)
    {
        var user = ctx.Principal;
        if (user is null || user.IsInRole(Admin)) return;
        var db = ctx.HttpContext.RequestServices.GetRequiredService<Kiswa.Data.AppDb>();
        var id = user.Org();
        var (active, hash) = user.IsInRole(Charity)
            ? await db.Charities.Where(c => c.Id == id).Select(c => new ValueTuple<bool, string>(c.Active, c.PasswordHash)).FirstOrDefaultAsync()
            : await db.Stores.Where(s => s.Id == id).Select(s => new ValueTuple<bool, string>(s.Active, s.PasswordHash)).FirstOrDefaultAsync();
        if (!active || user.FindFirstValue(Stamp) != StampOf(hash))
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync();
        }
    }

    public const string Stamp = "pw_stamp";
    /// <summary>A short fingerprint of the stored password hash, so a password change signs out other sessions.</summary>
    public static string StampOf(string? hash) => hash is null ? "" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(hash)))[..16];
}
