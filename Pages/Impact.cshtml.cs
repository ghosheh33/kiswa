using Kiswa.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

public class ImpactModel(AppDb db) : PageModel
{
    public int Children, Complete, Pieces, PiecesAccepted, Donors, Stores, Charities, Inspected, Passed;
    public double? AvgDays;
    public Dictionary<Method, int> ByMethod = new();
    public List<(Campaign Campaign, int Kids, int Done)> ByCampaign = new();

    public async Task OnGetAsync()
    {
        var kids = await db.Children.Include(c => c.Items).ToListAsync();
        Children = kids.Count;
        Complete = kids.Count(k => k.Complete);
        Pieces = kids.Sum(k => k.Items.Count);
        PiecesAccepted = kids.Sum(k => k.AcceptedCount);
        Donors = await db.Pledges.CountAsync(p => p.CancelledAt == null);
        Stores = await db.Stores.CountAsync();
        Charities = await db.Charities.CountAsync();
        var inspections = await db.Inspections.ToListAsync();
        Inspected = inspections.Count;
        Passed = inspections.Count(i => i.Accepted);
        var done = kids.Where(k => k.Complete).Select(k => (k.Items.Max(i => i.AcceptedAt) ?? DateTime.UtcNow) - k.CreatedAt).ToList();
        AvgDays = done.Count == 0 ? null : Math.Round(done.Average(d => d.TotalDays), 1);
        ByMethod = (await db.Items.Where(i => i.Status == ItemStatus.Accepted && i.Pledge != null).Select(i => i.Pledge!.Method).ToListAsync())
            .GroupBy(m => m).ToDictionary(g => g.Key, g => g.Count());
        ByCampaign = kids.GroupBy(k => k.Campaign).OrderBy(g => g.Key).Select(g => (g.Key, g.Count(), g.Count(k => k.Complete))).ToList();
    }
}
