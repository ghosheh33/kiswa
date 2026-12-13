using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.StoreArea;

public class IndexModel(AppDb db, Lang L) : PageModel
{
    public List<Pledge> Open { get; set; } = new();
    public List<Pledge> Done { get; set; } = new();
    public string? FindError { get; set; }
    public Kiswa.Data.Store Me { get; set; } = null!;
    public string? GoodsError { get; set; }
    public bool GoodsSaved { get; set; }

    public async Task OnGetAsync(bool saved = false)
    {
        GoodsSaved = saved;
        Me = (await db.Stores.FindAsync(User.Org()))!;
        await Pledges.ReleaseExpiredAsync(db);
        var all = await db.Pledges.Include(p => p.Items).Include(p => p.Child).ThenInclude(c => c.Charity)
            .Where(p => p.StoreId == User.Org() && p.Method == Method.Store && p.CancelledAt == null)
            .OrderBy(p => p.CreatedAt).ToListAsync();
        Open = all.Where(p => p.Items.Any(i => i.Status == ItemStatus.Reserved)).ToList();
        Done = all.Where(p => p.StoreSentAt != null).OrderByDescending(p => p.StoreSentAt).Take(20).ToList();
    }

    /// <summary>The store sets what it sells, including anything else in its own words.</summary>
    public async Task<IActionResult> OnPostGoodsAsync(List<string>? sells, string? sellsOther, string? phone)
    {
        var (s, other, error) = StoreGoods.Read(L, sells, sellsOther);
        if (error is null && !Pieces.IsPhone(phone)) error = L.T("اكتب رقم هاتف المتجر.", "Type the store's phone number.");
        if (error is not null)
        {
            await OnGetAsync();
            GoodsError = error;
            return Page();
        }
        var me = (await db.Stores.FindAsync(User.Org()))!;
        me.Sells = s;
        me.SellsOther = other;
        me.Phone = phone!.Trim();
        await db.SaveChangesAsync();
        return RedirectToPage(new { saved = true });
    }

    public async Task<IActionResult> OnPostFindAsync(string? code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (!code.StartsWith("KS-")) code = "KS-" + code;
        var p = await db.Pledges.FirstOrDefaultAsync(p => p.Code == code && p.StoreId == User.Org() && p.Method == Method.Store);
        if (p is not null) return RedirectToPage("/Store/Order", new { id = p.Id });
        await OnGetAsync();
        FindError = L.T("لا يوجد طلب بهذا الرمز لمتجرك.", "No order with this code for your store.");
        return Page();
    }
}
