using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;
using System.Text.Encodings.Web;
using System.Text.Unicode;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDb>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=kiswa.db"));
builder.Services.AddSingleton<QrService>();
builder.Services.AddSingleton<Invoices>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Lang>();
builder.Services.AddSingleton<Seo>();
// Compress only files with no secrets in them. Pages carry form tokens, so they are sent as they are.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ["text/css", "text/javascript", "application/javascript", "image/svg+xml", "application/xml", "text/plain"];
});
// Write Arabic as text, not as HTML character codes.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Login";
        o.AccessDeniedPath = "/Login";
        o.Cookie.Name = "kiswa.auth";
        o.Cookie.HttpOnly = true;
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
        o.Events.OnValidatePrincipal = Accounts.Validate;
    });
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy(Accounts.Charity, p => p.RequireRole(Accounts.Charity));
    o.AddPolicy(Accounts.Store, p => p.RequireRole(Accounts.Store));
    o.AddPolicy(Accounts.Admin, p => p.RequireRole(Accounts.Admin));
});

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/Charity", Accounts.Charity);
    o.Conventions.AuthorizeFolder("/Store", Accounts.Store);
    o.Conventions.AuthorizeFolder("/Admin", Accounts.Admin);
})
// Required-field messages are written by each page in the reader's language.
.AddMvcOptions(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// Hosts such as Replit sit behind a proxy that ends HTTPS, so trust its forwarded headers.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();
app.UseForwardedHeaders();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    Database.Prepare(db, app.Logger);
    if (app.Configuration.GetValue("SeedDemoData", true))
        Seed.Run(db, app.Configuration["DemoPassword"] ?? "kiswa2026");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

// A missing page answers 404 with a page that points back to the main sections.
app.UseStatusCodePagesWithReExecute("/Error");
app.UseResponseCompression();
// A file linked with its version (?v=) never changes, so browsers may keep it for a year.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = f => f.Context.Response.Headers.CacheControl =
        f.Context.Request.Query.ContainsKey("v") ? "public,max-age=31536000,immutable" : "public,max-age=86400"
});
app.Use(Lang.Middleware);
app.Use(Seo.Middleware);
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapSeo();

// Language switch: sets the cookie and goes back to the same page.
app.MapGet("/lang/{code}", (string code, string? back, HttpContext ctx) =>
{
    Lang.SetCookie(ctx.Response, code == "en" ? "en" : "ar");
    var target = !string.IsNullOrEmpty(back) && back.StartsWith('/') && !back.StartsWith("//") && !back.StartsWith("/\\") ? back : "/";
    return Results.LocalRedirect(target);
});

// Warm reminders for a donor's own pledge. The token in the link is the donor's key, as on /p/{token}.
static Task<Pledge?> LoadPledge(AppDb db, string token) => db.Pledges
    .Include(p => p.Items).Include(p => p.Child)
    .FirstOrDefaultAsync(p => p.Token == token);

static string PledgeLink(HttpRequest r, string token) => $"{r.Scheme}://{r.Host}/p/{token}";

app.MapGet("/p/{token}/reminder.ics", async (string token, AppDb db, Lang L, HttpContext ctx) =>
{
    await Pledges.ReleaseExpiredAsync(db);
    var p = await LoadPledge(db, token);
    if (p is null || !Reminders.Due(p)) return Results.NotFound();
    var ics = Reminders.Calendar(p, L.En, PledgeLink(ctx.Request, token), L.Content(p.DonorName));
    return Results.File(System.Text.Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"kiswa-{p.Code}.ics");
});

app.MapGet("/p/{token}/reminder", async (string token, AppDb db, Lang L, HttpContext ctx) =>
{
    await Pledges.ReleaseExpiredAsync(db);
    var p = await LoadPledge(db, token);
    if (p is null) return Results.NotFound();
    var due = Reminders.Due(p);
    return Results.Json(new
    {
        due,
        urgent = due && Reminders.Urgent(p),
        code = p.Code,
        child = p.Child.Code,
        title = due ? Reminders.Headline(p, L.En) : null,
        body = due ? Reminders.Message(p, L.En, null, L.Content(p.DonorName)) : null,
        url = $"/p/{token}",
        expiresAt = DateTime.SpecifyKind(p.ExpiresAt, DateTimeKind.Utc).ToString("o")
    });
});

app.Run();
