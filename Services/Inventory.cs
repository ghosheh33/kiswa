using Kiswa.Data;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Services;

/// <summary>
/// The inventory between a store and a charity: every piece a donor ordered through the store for the charity's children,
/// with where it stands. The store and the charity read the same record, each from its own side.
/// </summary>
public class InventoryData
{
    public record Party(int Id, string Code, string Name);
    public record Bucket(string Ar, string En, string Tone, ItemStatus[] Statuses);

    /// <summary>The four stages a piece passes between the store and the charity.</summary>
    public static readonly Bucket[] Buckets =
    {
        new("طُلبت ولم تُرسل", "Ordered, not sent yet", "warm", new[] { ItemStatus.Reserved }),
        new("أُرسلت وتنتظر الفحص", "Sent, waiting for the check", "wait", new[] { ItemStatus.Sent, ItemStatus.Funded }),
        new("استُلمت وقُبلت", "Received and accepted", "ok", new[] { ItemStatus.Accepted }),
        new("لم تُقبل", "Not accepted", "bad", new[] { ItemStatus.Rejected }),
    };

    public bool ForStore { get; init; }
    public List<Party> Parties { get; init; } = new();
    public int? With { get; init; }
    public List<Pledge> Pledges { get; init; } = new();

    public IEnumerable<NeedItem> Items => Pledges.SelectMany(p => p.Items);
    public int PartyId(Pledge p) => ForStore ? p.Child.CharityId : p.StoreId ?? 0;
    public decimal Invoiced(IEnumerable<Pledge> ps) => ps.Where(p => p.StoreSentAt != null).Sum(p => p.InvoiceTotal ?? 0);

    /// <summary>Loads the store-method pledges of one store (forStore) or of one charity's children, optionally with one counterparty.</summary>
    public static async Task<InventoryData> LoadAsync(AppDb db, Lang L, bool forStore, int org, int? with)
    {
        await Kiswa.Services.Pledges.ReleaseExpiredAsync(db);
        var all = await db.Pledges.Include(p => p.Items).Include(p => p.Child).ThenInclude(c => c.Charity).Include(p => p.Store)
            .Where(p => p.Method == Method.Store && p.StoreId != null && p.CancelledAt == null)
            .Where(p => forStore ? p.StoreId == org : p.Child.CharityId == org)
            .OrderByDescending(p => p.CreatedAt).ToListAsync();
        all = all.Where(p => p.Items.Count > 0).ToList();
        var parties = forStore
            ? all.Select(p => p.Child.Charity).DistinctBy(c => c.Id).Select(c => new Party(c.Id, c.Code, L.Name(c)))
            : all.Select(p => p.Store!).DistinctBy(s => s.Id).Select(s => new Party(s.Id, s.Code, L.Name(s)));
        var data = new InventoryData { ForStore = forStore, Parties = parties.OrderBy(p => p.Code).ToList() };
        var w = data.Parties.Any(p => p.Id == with) ? with : null;
        return new InventoryData
        {
            ForStore = forStore, Parties = data.Parties, With = w,
            Pledges = w is null ? all : all.Where(p => data.PartyId(p) == w).ToList()
        };
    }
}
