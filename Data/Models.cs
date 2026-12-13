namespace Kiswa.Data;

public enum Gender { Boy, Girl }
public enum Campaign { Eid, Winter, School }

/// <summary>Each clothing item is tracked on its own, from listed to accepted by the charity.</summary>
public enum ItemStatus
{
    Available,  // listed, nobody has taken it
    Reserved,   // a donor took it on; held for them until the pledge expires
    Funded,     // money pledge: the charity confirmed it received the money
    Sent,       // store pledge: the store prepared it and sent it to the charity
    Accepted,   // the charity received it and it passed inspection
    Rejected    // it failed inspection; the donor can exchange it, or the charity releases it
}

/// <summary>The three ways a donor can provide clothes.</summary>
public enum Method { Money, Store, Self }

public class Charity
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public string Area { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public List<Child> Children { get; set; } = new();
}

public class Store
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public string Area { get; set; } = "";
    /// <summary>What the store sells, as item type keys separated by commas, e.g. "shirt,trousers".</summary>
    /// <summary>Comma list of store categories, see Labels.StoreCategories (men, women, boys, girls, shoes).</summary>
    public string Sells { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}

public class Child
{
    public int Id { get; set; }
    public int CharityId { get; set; }
    public Charity Charity { get; set; } = null!;
    /// <summary>Public code shown instead of any name or photo, e.g. K-0007.</summary>
    public string Code { get; set; } = "";
    public Gender Gender { get; set; }
    public string AgeBand { get; set; } = "";
    public Campaign Campaign { get; set; }
    public string? ShirtSize { get; set; }
    public string? PantsSize { get; set; }
    public string? ShoeSize { get; set; }
    /// <summary>Seen only by the charity.</summary>
    public string? PrivateNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<NeedItem> Items { get; set; } = new();

    public int AcceptedCount => Items.Count(i => i.Status == ItemStatus.Accepted);
    public int Percent => Items.Count == 0 ? 0 : (int)Math.Round(100.0 * AcceptedCount / Items.Count);
    public bool Complete => Items.Count > 0 && Items.All(i => i.Status == ItemStatus.Accepted);
    public int OpenCount => Items.Count(i => i.Status == ItemStatus.Available);
}

public class NeedItem
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;
    /// <summary>Item type key, see Labels.ItemTypes.</summary>
    public string Type { get; set; } = "";
    /// <summary>The name the charity wrote when the type is "other".</summary>
    public string? CustomName { get; set; }
    public string Size { get; set; } = "";
    public string? Notes { get; set; }
    /// <summary>Estimated price in Jordanian dinars, used for money pledges.</summary>
    public int Price { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Available;
    public int? PledgeId { get; set; }
    public Pledge? Pledge { get; set; }
    public string? RejectReason { get; set; }
    public DateTime? AcceptedAt { get; set; }
}

public class Pledge
{
    public int Id { get; set; }
    /// <summary>Short code the donor shows at the store or the charity.</summary>
    public string Code { get; set; } = "";
    /// <summary>Secret part of the donor's tracking link.</summary>
    public string Token { get; set; } = "";
    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;
    public Method Method { get; set; }
    public bool FullSponsorship { get; set; }
    public string DonorName { get; set; } = "";
    public string DonorPhone { get; set; } = "";
    public int? StoreId { get; set; }
    public Store? Store { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? MoneyReceivedAt { get; set; }
    public DateTime? StoreSentAt { get; set; }
    public string? InvoiceFile { get; set; }
    public string? InvoiceBy { get; set; }
    public decimal? InvoiceTotal { get; set; }
    public DateTime? InvoiceAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public List<NeedItem> Items { get; set; } = new();
    public List<Inspection> Inspections { get; set; } = new();

    public int Total => Items.Sum(i => i.Price);
}

/// <summary>The charity's check of one item: new, the right size, with an invoice.</summary>
public class Inspection
{
    public int Id { get; set; }
    public int NeedItemId { get; set; }
    public NeedItem NeedItem { get; set; } = null!;
    public int PledgeId { get; set; }
    public bool IsNew { get; set; }
    public bool SizeMatches { get; set; }
    public bool HasInvoice { get; set; }
    public bool Accepted { get; set; }
    public string? Reason { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
