using Kiswa.Data;
using Kiswa.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Kiswa.Pages.CharityArea;

public class InventoryModel(AppDb db, Lang L) : PageModel
{
    public InventoryData Data { get; set; } = new();

    public async Task OnGetAsync(int? with) => Data = await InventoryData.LoadAsync(db, L, false, User.Org(), with);
}
