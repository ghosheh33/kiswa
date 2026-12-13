using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class KidModel(AppDb db) : PageModel
{
    public Child? Kid { get; set; }
    public bool Added { get; set; }

    Task<Child?> Load(int id) => db.Children.Include(c => c.Items).ThenInclude(i => i.Pledge)
        .FirstOrDefaultAsync(c => c.Id == id && c.CharityId == User.Org());

    public async Task<IActionResult> OnGetAsync(int id, bool added = false) { Added = added; Kid = await Load(id); return Kid is null ? NotFound() : Page(); }

    public async Task<IActionResult> OnPostAddItemAsync(int id, string type, string? size, string? notes, int? price)
    {
        Kid = await Load(id);
        var t = Labels.Type(type);
        if (Kid is null || t is null) return NotFound();
        var s = string.IsNullOrWhiteSpace(size) ? (t.SizeFrom switch { "pants" => Kid.PantsSize, "shoe" => Kid.ShoeSize, _ => Kid.ShirtSize }) ?? "-" : size.Trim();
        Kid.Items.Add(new NeedItem
        {
            Type = type, Size = s[..Math.Min(s.Length, 20)], Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()[..Math.Min(notes.Trim().Length, 100)],
            Price = price is > 0 and < 1000 ? price.Value : t.Price
        });
        await db.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    /// <summary>Only a piece nobody has taken on can be removed.</summary>
    public async Task<IActionResult> OnPostRemoveAsync(int id, int itemId)
    {
        Kid = await Load(id);
        var item = Kid?.Items.FirstOrDefault(i => i.Id == itemId && i.Status == ItemStatus.Available);
        if (item is not null) { db.Items.Remove(item); await db.SaveChangesAsync(); }
        return RedirectToPage(new { id });
    }

    /// <summary>Gives a held or rejected piece back to other donors, for example when a donor stops answering.</summary>
    public async Task<IActionResult> OnPostReleaseAsync(int id, int itemId)
    {
        Kid = await Load(id);
        var item = Kid?.Items.FirstOrDefault(i => i.Id == itemId && i.Status is ItemStatus.Reserved or ItemStatus.Rejected);
        if (item is not null) { item.Status = ItemStatus.Available; item.PledgeId = null; item.RejectReason = null; await db.SaveChangesAsync(); }
        return RedirectToPage(new { id });
    }
}
