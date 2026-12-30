using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Xml.Linq;
using Microsoft.AspNetCore.WebUtilities;

namespace Kiswa.Services;

/// <summary>
/// What search engines see. Arabic lives at each page's plain address and English at the same address
/// with ?lang=en, so a crawler, which carries no language cookie, finds each language at its own URL.
/// </summary>
public class Seo(IConfiguration config)
{
    /// <summary>The pages worth finding in search, by their canonical path. Every other page is kept out.</summary>
    public static readonly string[] Public = ["/", "/Children", "/Stores"];

    /// <summary>The site's public address: PublicBaseUrl when it is set, otherwise the address this request came to.</summary>
    public string BaseUrl(HttpRequest req)
    {
        var configured = config["PublicBaseUrl"];
        return string.IsNullOrWhiteSpace(configured) ? $"{req.Scheme}://{req.Host}{req.PathBase}" : configured.TrimEnd('/');
    }

    /// <summary>A page's full address in one language.</summary>
    public string Url(HttpRequest req, string path, bool en) => BaseUrl(req) + path + (en ? "?lang=en" : "");

    /// <summary>Each language's address of a page, and the one to show when neither language fits the reader.</summary>
    public IEnumerable<(string Lang, string Href)> Alternates(HttpRequest req, string path) =>
        [("ar", Url(req, path, false)), ("en", Url(req, path, true)), ("x-default", Url(req, path, false))];

    /// <summary>The same page in the other language, keeping its filters.</summary>
    public static string Switch(HttpRequest req, bool toEnglish)
    {
        var kept = QueryHelpers.ParseQuery(req.QueryString.Value)
            .Where(q => !q.Key.Equals("lang", StringComparison.OrdinalIgnoreCase))
            .SelectMany(q => q.Value.Select(v => KeyValuePair.Create(q.Key, v)));
        return req.PathBase + req.Path + QueryString.Create(kept).Add("lang", toEnglish ? "en" : "ar");
    }

    /// <summary>The robots rule for a path, or null when the page may be indexed.</summary>
    /// <remarks>
    /// A child's page stays out of search to protect the children, but can still be shared and followed.
    /// Dashboards, sign-in and pledge links stay out and aren't followed. Robots.txt blocks none of them,
    /// so crawlers can read this rule.
    /// </remarks>
    public static string? Robots(PathString path)
    {
        var p = path.Value ?? "/";
        if (Under(p, "/Child")) return "noindex";
        return Closed.Any(c => Under(p, c)) ? "noindex, nofollow" : null;
    }

    static readonly string[] Closed = ["/Charity", "/Store", "/Admin", "/p", "/Login", "/Password", "/Error"];

    static bool Under(string path, string segment) =>
        path.Equals(segment, StringComparison.OrdinalIgnoreCase) || path.StartsWith(segment + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Sends the robots rule as a header too, so calendar files and other answers that aren't pages carry it.</summary>
    public static Task Middleware(HttpContext ctx, Func<Task> next)
    {
        if (Robots(ctx.Request.Path) is { } rule) ctx.Response.Headers["X-Robots-Tag"] = rule;
        return next();
    }

    public string RobotsTxt(HttpRequest req) => $"User-agent: *\nDisallow: /lang/\n\nSitemap: {BaseUrl(req)}/sitemap.xml\n";

    public string Sitemap(HttpRequest req)
    {
        XNamespace sm = "http://www.sitemaps.org/schemas/sitemap/0.9", xhtml = "http://www.w3.org/1999/xhtml";
        var urls = from path in Public
                   from en in new[] { false, true }
                   select new XElement(sm + "url",
                       new XElement(sm + "loc", Url(req, path, en)),
                       Alternates(req, path).Select(a => new XElement(xhtml + "link",
                           new XAttribute("rel", "alternate"), new XAttribute("hreflang", a.Lang), new XAttribute("href", a.Href))));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + new XElement(sm + "urlset", new XAttribute(XNamespace.Xmlns + "xhtml", xhtml), urls);
    }

    /// <summary>A short guide to the public pages for AI assistants that read llms.txt.</summary>
    public string LlmsTxt(HttpRequest req)
    {
        string U(string path, bool en = false) => Url(req, path, en);
        return $"""
            # كسوة (Kiswa)

            > كسوة منصة تربط المتبرعين بجمعيات الأيتام والمتاجر المشاركة، لكسوة الأطفال الأيتام بملابس جديدة وبالمقاس: كسوة كاملة أو قطعة بقطعة. لا تعرض اسم أي طفل ولا صورته ولا عنوانه، بل رمزه ومقاساته فقط.

            Kiswa connects donors with orphan charities and partner stores to clothe orphaned children in new clothes in the right size: a full outfit or one piece at a time. It never shows a child's name, photo or address, only a code and sizes.

            ## الصفحات

            - [الرئيسية]({U("/")}): كيف تعمل كسوة، في أربع خطوات.
            - [أطفال ينتظرون كسوتهم]({U("/Children")}): الأطفال الذين ما زالت قطع كسوتهم تنتظر متبرعاً.
            - [المتاجر المشاركة]({U("/Stores")}): متاجر ملابس الأطفال التي تجهّز القطع وترسلها إلى الجمعية مع الفاتورة.

            ## Pages in English

            - [Home]({U("/", true)}): how Kiswa works, in four steps.
            - [Children waiting for clothes]({U("/Children", true)}): children whose pieces still need a donor.
            - [Partner stores]({U("/Stores", true)}): children's clothing stores that prepare the pieces and send them to the charity with the invoice.

            """;
    }
}

/// <summary>JSON-LD for search engines, written by the serializer so text can't break out of its script tag.</summary>
public static class SchemaOrg
{
    static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    public static string Serialize(object node) => JsonSerializer.Serialize(node, Options);

    public static Dictionary<string, object> Node(string type, params (string Name, object? Value)[] properties)
    {
        var node = new Dictionary<string, object> { ["@context"] = "https://schema.org", ["@type"] = type };
        foreach (var (name, value) in properties)
            if (value is not null) node[name] = value;
        return node;
    }
}

public static class SeoEndpoints
{
    public static void MapSeo(this WebApplication app)
    {
        app.MapGet("/robots.txt", (Seo seo, HttpRequest req) => Results.Text(seo.RobotsTxt(req), "text/plain; charset=utf-8"));
        app.MapGet("/sitemap.xml", (Seo seo, HttpRequest req) => Results.Text(seo.Sitemap(req), "application/xml; charset=utf-8"));
        app.MapGet("/llms.txt", (Seo seo, HttpRequest req) => Results.Text(seo.LlmsTxt(req), "text/plain; charset=utf-8"));
    }
}
