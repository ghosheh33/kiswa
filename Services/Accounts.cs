using System.Security.Claims;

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
}
