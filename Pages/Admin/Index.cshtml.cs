using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.AdminArea;

/// <summary>Read-only view of the whole platform for the admin: every charity, store and pledge.</summary>
public class IndexModel(AppDb db) : PageModel
{
    public record CharityRow(Kiswa.Data.Charity Charity, int Kids, int Complete, int Open, int OnTheWay, int Accepted, int ActivePledges);
    public record StoreRow(Kiswa.Data.Store Store, int Orders, int Waiting, int Sent, int Accepted);

    public int Kids, Complete, Pieces, Accepted, Open, ActivePledges, Overdue;
    public int MoneyPromised, MoneyReceived;
    public Dictionary<ItemStatus, int> ByStatus { get; set; } = new();
    public List<CharityRow> Charities { get; set; } = new();
    public List<StoreRow> Stores { get; set; } = new();
    public List<Pledge> Recent { get; set; } = new();

    public async Task OnGetAsync()
    {
        await Pledges.ReleaseExpiredAsync(db);
        var kids = await db.Children.Include(c => c.Items).ToListAsync();
        var items = kids.SelectMany(k => k.Items).ToList();
        Kids = kids.Count; Complete = kids.Count(k => k.Complete);
        Pieces = items.Count; Accepted = items.Count(i => i.Status == ItemStatus.Accepted); Open = kids.Sum(k => k.OpenCount);
        ByStatus = Enum.GetValues<ItemStatus>().ToDictionary(s => s, s => items.Count(i => i.Status == s));

        var pledges = await db.Pledges.Include(p => p.Items).Include(p => p.Child).ThenInclude(c => c.Charity).Include(p => p.Store)
            .OrderByDescending(p => p.CreatedAt).ToListAsync();
        var active = pledges.Where(p => p.CancelledAt == null).ToList();
        ActivePledges = active.Count;
        var now = DateTime.UtcNow;
        Overdue = active.Count(p => p.Items.Any(i => i.Status == ItemStatus.Reserved) && p.ExpiresAt - now < TimeSpan.FromDays(2));
        var money = active.Where(p => p.Method == Method.Money).ToList();
        MoneyPromised = money.Where(p => p.MoneyReceivedAt == null).Sum(p => p.Total);
        MoneyReceived = money.Where(p => p.MoneyReceivedAt != null).Sum(p => p.Total);

        var onTheWay = new[] { ItemStatus.Reserved, ItemStatus.Funded, ItemStatus.Sent };
        Charities = (await db.Charities.OrderBy(c => c.Code).ToListAsync()).Select(c =>
        {
            var ck = kids.Where(k => k.CharityId == c.Id).ToList();
            var ci = ck.SelectMany(k => k.Items).ToList();
            return new CharityRow(c, ck.Count, ck.Count(k => k.Complete), ck.Sum(k => k.OpenCount),
                ci.Count(i => onTheWay.Contains(i.Status)), ci.Count(i => i.Status == ItemStatus.Accepted),
                active.Count(p => p.Child.CharityId == c.Id));
        }).ToList();

        Stores = (await db.Stores.OrderBy(s => s.Code).ToListAsync()).Select(s =>
        {
            var so = active.Where(p => p.StoreId == s.Id).ToList();
            var si = so.SelectMany(p => p.Items).ToList();
            return new StoreRow(s, so.Count, so.Count(p => p.Items.Any(i => i.Status == ItemStatus.Reserved)),
                si.Count(i => i.Status == ItemStatus.Sent), si.Count(i => i.Status == ItemStatus.Accepted));
        }).ToList();

        Recent = pledges.Take(15).ToList();
    }
}
