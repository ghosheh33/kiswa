using System.Text.RegularExpressions;
using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

public class ChildModel(AppDb db, Lang L) : PageModel
{
    public Child? Kid { get; set; }
    public List<Kiswa.Data.Store> Stores { get; set; } = new();

    [BindProperty] public string Scope { get; set; } = "all";
    [BindProperty] public List<int> ItemIds { get; set; } = new();
    [BindProperty] public Method Method { get; set; } = Method.Money;
    [BindProperty] public int? StoreId { get; set; }
    [BindProperty] public string? DonorName { get; set; }
    [BindProperty] public string? DonorPhone { get; set; }

    async Task Load(string code)
    {
        await Pledges.ReleaseExpiredAsync(db);
        Kid = await db.Children.Include(c => c.Items).Include(c => c.Charity).Include(c => c.Drive)
            .FirstOrDefaultAsync(c => c.Code == code && c.Charity.Active);
        if (Kid is null) Response.StatusCode = StatusCodes.Status404NotFound;
        Stores = await db.Stores.Where(s => s.Active).OrderBy(s => s.Code).ToListAsync();
    }

    public async Task OnGetAsync(string code) => await Load(code);

    public async Task<IActionResult> OnPostAsync(string code)
    {
        await Load(code);
        if (Kid is null) return Page();
        if (!Pledges.Open(Kid))
        {
            ModelState.AddModelError("", L.T("حملة هذا الطفل ليست مفتوحة الآن.", "This child's campaign isn't open now."));
            return Page();
        }

        var open = Kid.Current.Where(i => i.Status == ItemStatus.Available).ToList();
        var chosen = Scope == "all" ? open : open.Where(i => ItemIds.Contains(i.Id)).ToList();
        if (chosen.Count == 0)
            ModelState.AddModelError("", L.T("اختر قطعة واحدة على الأقل.", "Choose at least one piece."));
        if (string.IsNullOrWhiteSpace(DonorName) || DonorName.Trim().Length > 60)
            ModelState.AddModelError(nameof(DonorName), L.T("اكتب اسمك، أو «فاعل خير» إن أردت.", "Write your name, or \"anonymous donor\" if you prefer."));
        if (!Pieces.IsPhone(DonorPhone))
            ModelState.AddModelError(nameof(DonorPhone), L.T("اكتب رقم هاتف صحيحاً لتتواصل معك الجمعية.", "Write a valid phone number so the charity can reach you."));

        Kiswa.Data.Store? store = null;
        if (Method == Method.Store)
        {
            store = Stores.FirstOrDefault(s => s.Id == StoreId);
            if (store is null)
                ModelState.AddModelError(nameof(StoreId), L.T("اختر المتجر الذي ستشتري منه.", "Choose the store you'll buy from."));
            else
            {
                var sells = store.Sells.Split(',', StringSplitOptions.RemoveEmptyEntries);
                var missing = chosen.Where(i => !Labels.StoreFits(sells, i.Type, Kid.Gender)).Select(i => L.Item(i)).Distinct().ToList();
                if (missing.Count > 0)
                    ModelState.AddModelError(nameof(StoreId), L.T($"هذا المتجر لا يبيع: {string.Join("، ", missing)}. اختر متجراً آخر أو قطعاً أخرى.",
                        $"This store doesn't sell: {string.Join(", ", missing)}. Choose another store or other pieces."));
            }
        }
        if (!ModelState.IsValid) return Page();

        var pledge = new Pledge
        {
            Code = await UniqueCode(), Token = Security.NewToken(), ChildId = Kid.Id, Method = Method,
            FullSponsorship = Scope == "all" && chosen.Count == open.Count && open.Count == Kid.Current.Count(i => i.Status != ItemStatus.Accepted),
            DonorName = DonorName!.Trim(), DonorPhone = DonorPhone!.Trim(), StoreId = store?.Id,
            ExpiresAt = Pledges.HoldUntil(Kid.Drive)
        };
        db.Pledges.Add(pledge);
        await db.SaveChangesAsync();

        var won = await Pledges.ReserveAsync(db, pledge.Id, Kid.Id, chosen.Select(i => i.Id));
        if (won.Count == 0)
        {
            db.Pledges.Remove(pledge);
            await db.SaveChangesAsync();
            await Load(code);
            ModelState.AddModelError("", L.T("سبقك متبرع آخر إلى هذه القطع. اختر من القطع المتبقية.", "Another donor took these pieces just before you. Please choose from what's left."));
            return Page();
        }
        return RedirectToPage("/P", new { token = pledge.Token, fresh = true, missed = chosen.Count - won.Count });
    }

    async Task<string> UniqueCode()
    {
        while (true)
        {
            var c = Security.NewPledgeCode();
            if (!await db.Pledges.AnyAsync(p => p.Code == c)) return c;
        }
    }
}
