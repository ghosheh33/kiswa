using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Pages.CharityArea;

public class KidModel(AppDb db, Lang L) : PageModel
{
    public Child? Kid { get; set; }
    public bool Added { get; set; }
    public string? Error { get; set; }

    Task<Child?> Load(int id) => db.Children.Include(c => c.Items).ThenInclude(i => i.Pledge)
        .FirstOrDefaultAsync(c => c.Id == id && c.CharityId == User.Org());

    public async Task<IActionResult> OnGetAsync(int id, bool added = false) { Added = added; Kid = await Load(id); return Kid is null ? NotFound() : Page(); }

    /// <summary>Every piece needs its own size, and an "other" piece needs a name.</summary>
    public async Task<IActionResult> OnPostAddItemAsync(int id, string type, string? customName, string? size, string? notes, int? price)
    {
        Kid = await Load(id);
        var t = Labels.Type(type);
        if (Kid is null || t is null) return NotFound();
        var name = Pieces.Clean(customName, 40);
        var s = Pieces.Clean(size, 20);
        if (type == Labels.Other && name is null) Error = L.T("اكتب اسم القطعة عند اختيار «أخرى».", "Write the piece's name when you choose Other.");
        else if (s is null) Error = L.T("اكتب مقاس القطعة.", "Enter the piece's size.");
        if (Error is not null) return Page();
        Kid.Items.Add(new NeedItem
        {
            Type = type, CustomName = type == Labels.Other ? name : null, Size = s!, Notes = Pieces.Clean(notes, 100),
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
