using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

public class ChildrenModel(AppDb db) : PageModel
{
    public List<Child> Kids { get; set; } = new();
    public List<Kiswa.Data.Charity> Charities { get; set; } = new();
    public Campaign? Campaign { get; set; }
    public Gender? Gender { get; set; }
    public string? Age { get; set; }
    public int? CharityId { get; set; }
    public bool ShowComplete { get; set; }

    public async Task OnGetAsync(Campaign? campaign, Gender? gender, string? age, int? charity, bool complete = false)
    {
        await Pledges.ReleaseExpiredAsync(db);
        (Campaign, Gender, Age, CharityId, ShowComplete) = (campaign, gender, age, charity, complete);
        Charities = await db.Charities.Where(c => c.Active).OrderBy(c => c.Code).ToListAsync();
        var today = Labels.Today();
        // Only children whose campaign is open now are shown to donors.
        var q = db.Children.Include(c => c.Items).Include(c => c.Charity).Include(c => c.Drive)
            .Where(c => c.Charity.Active && (c.Drive == null || (c.Drive.StartsOn <= today && c.Drive.EndsOn >= today)));
        if (campaign is not null) q = q.Where(c => c.Campaign == campaign);
        if (gender is not null) q = q.Where(c => c.Gender == gender);
        if (!string.IsNullOrEmpty(age)) q = q.Where(c => c.AgeBand == age);
        if (charity is not null) q = q.Where(c => c.CharityId == charity);
        var all = await q.ToListAsync();
        Kids = all.Where(k => k.Current.Count > 0 && (complete || !k.Complete))
            // Children with the most still needed first, so help goes where it's missing.
            .OrderBy(k => k.Complete).ThenBy(k => k.Percent).ThenBy(k => k.Code).ToList();
    }
}
