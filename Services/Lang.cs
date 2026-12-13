using Kiswa.Data;

namespace Kiswa.Services;

/// <summary>
/// Arabic is the default. English is chosen with the language switch (or ?lang=en on any link)
/// and kept in a cookie. Text is written in pairs, T("عربي", "English"), so no string can go missing.
/// </summary>
public class Lang(IHttpContextAccessor http)
{
    public const string Cookie = "kiswa.lang";

    public bool En
    {
        get
        {
            var ctx = http.HttpContext;
            if (ctx is null) return false;
            if (ctx.Items.TryGetValue(Cookie, out var v) && v is string s) return s == "en";
            return ctx.Request.Cookies[Cookie] == "en";
        }
    }

    public string Code => En ? "en" : "ar";
    public string Dir => En ? "ltr" : "rtl";
    public string T(string ar, string en) => En ? en : ar;

    public string Status(ItemStatus s) => Labels.Status(s, En);
    public string Type(string key) => Labels.TypeName(key, En);
    /// <summary>A piece's name: the type, or the name the charity wrote for "other".</summary>
    public string Item(NeedItem i) => i.Type == Labels.Other && !string.IsNullOrWhiteSpace(i.CustomName) ? i.CustomName : Type(i.Type);
    public string Category(string key) => Labels.CategoryName(key, En);
    public string Categories(string sells) => string.Join(T("، ", ", "), sells.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Category));
    /// <summary>What a store sells, with its own words in place of "other".</summary>
    public string Categories(Store s) => string.Join(T("، ", ", "), s.Sells.Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(k => k == Labels.Other && !string.IsNullOrWhiteSpace(s.SellsOther) ? s.SellsOther : Category(k)));
    /// <summary>A campaign with its dates, e.g. "Winter clothes (2026-12-01 – 2027-01-31)".</summary>
    /// <remarks>The dates are wrapped in a left-to-right isolate so they keep their order inside Arabic text.</remarks>
    public string Drive(Drive d) => $"{Campaign(d.Kind)} (\u2066{Labels.Date(d.StartsOn)} – {Labels.Date(d.EndsOn)}\u2069)";
    public string Gender(Gender g) => Labels.Gender(g, En);
    public string Campaign(Campaign c) => Labels.Campaign(c, En);
    public string Method(Method m) => Labels.Method(m, En);
    public string Name(Charity c) => En && !string.IsNullOrEmpty(c.NameEn) ? c.NameEn : c.Name;
    public string Name(Store s) => En && !string.IsNullOrEmpty(s.NameEn) ? s.NameEn : s.Name;
    public string Money(int jod) => En ? $"{jod} JOD" : $"{jod} دينار";
    public string Money(decimal jod) => En ? $"{jod:0.##} JOD" : $"{jod:0.##} دينار";
    /// <summary>Shows the English for the built-in demo data. Real data is shown as it was written.</summary>
    public string Content(string? text) => text is null ? "" : En && Seed.English.TryGetValue(text, out var e) ? e : text;

    public static void SetCookie(HttpResponse res, string lang) =>
        res.Cookies.Append(Cookie, lang, new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax, HttpOnly = true
        });

    /// <summary>Lets ?lang=en or ?lang=ar on any link set the language, for links shared with others.</summary>
    public static async Task Middleware(HttpContext ctx, Func<Task> next)
    {
        var q = ctx.Request.Query["lang"].ToString();
        if (q is "en" or "ar")
        {
            ctx.Items[Cookie] = q;
            SetCookie(ctx.Response, q);
        }
        await next();
    }
}
