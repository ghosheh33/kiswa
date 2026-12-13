using Kiswa.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages;

public class IndexModel(AppDb db) : PageModel
{
    public int Children, Complete, ItemsAccepted, ItemsNeeded, Donors, Stores;

    public async Task OnGetAsync()
    {
        var kids = await db.Children.Include(c => c.Items).ToListAsync();
        Children = kids.Count;
        Complete = kids.Count(k => k.Complete);
        ItemsAccepted = kids.Sum(k => k.AcceptedCount);
        ItemsNeeded = kids.Sum(k => k.OpenCount);
        Donors = await db.Pledges.CountAsync(p => p.CancelledAt == null);
        Stores = await db.Stores.CountAsync();
    }
}
