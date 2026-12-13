namespace Kiswa.Data;

public record ItemType(string Key, string Ar, string En, int Price, string SizeFrom);

public static class Labels
{
    /// <summary>Clothing types. SizeFrom says which of the child's sizes fills in by default.</summary>
    public static readonly ItemType[] ItemTypes =
    {
        new("shirt", "قميص أو بلوزة", "Shirt or blouse", 8, "shirt"),
        new("trousers", "بنطال", "Trousers", 10, "pants"),
        new("dress", "فستان", "Dress", 15, "shirt"),
        new("jacket", "جاكيت شتوي", "Winter jacket", 20, "shirt"),
        new("sweater", "كنزة صوف", "Wool sweater", 10, "shirt"),
        new("pyjamas", "بيجامة", "Pyjamas", 8, "shirt"),
        new("uniform", "زي مدرسي", "School uniform", 15, "shirt"),
        new("shoes", "حذاء", "Shoes", 15, "shoe"),
        new("socks", "جوارب (3 أزواج)", "Socks (3 pairs)", 3, "shoe"),
        new("underwear", "ملابس داخلية", "Underwear set", 6, "pants"),
        new("other", "أخرى", "Other", 10, "shirt"),
    };

    /// <summary>"Other" is a piece the charity names itself, kept in NeedItem.CustomName.</summary>
    public const string Other = "other";

    public static ItemType? Type(string key) => ItemTypes.FirstOrDefault(t => t.Key == key);
    public static string TypeName(string key, bool en) => Type(key) is { } t ? (en ? t.En : t.Ar) : key;

    public static readonly string[] AgeBands = { "2-4", "5-7", "8-10", "11-13", "14-17" };

    public static string Gender(Gender g, bool en) => g == Data.Gender.Boy ? (en ? "Boy" : "ولد") : (en ? "Girl" : "بنت");

    public static string Campaign(Campaign c, bool en) => c switch
    {
        Data.Campaign.Eid => en ? "Eid clothes" : "كسوة العيد",
        Data.Campaign.Winter => en ? "Winter clothes" : "كسوة الشتاء",
        Data.Campaign.School => en ? "Back to school" : "العودة إلى المدارس",
        _ => c.ToString()
    };

    public static string Status(ItemStatus s, bool en) => s switch
    {
        ItemStatus.Available => en ? "Needed" : "مطلوبة",
        ItemStatus.Reserved => en ? "Reserved by a donor" : "محجوزة لمتبرع",
        ItemStatus.Funded => en ? "Paid for" : "تم التبرع بثمنها",
        ItemStatus.Sent => en ? "Sent by the store" : "أرسلها المتجر",
        ItemStatus.Accepted => en ? "Received and checked" : "استُلمت وفُحصت",
        ItemStatus.Rejected => en ? "Didn't pass the check" : "لم تجتز الفحص",
        _ => s.ToString()
    };

    public static string StatusClass(ItemStatus s) => s switch
    {
        ItemStatus.Available => "st st-available",
        ItemStatus.Reserved => "st st-reserved",
        ItemStatus.Funded or ItemStatus.Sent => "st st-pending",
        ItemStatus.Accepted => "st st-accepted",
        ItemStatus.Rejected => "st st-rejected",
        _ => "st"
    };

    /// <summary>Material Symbols icon for each status.</summary>
    public static string StatusIcon(ItemStatus s) => s switch
    {
        ItemStatus.Available => "add_circle",
        ItemStatus.Reserved => "bookmark_added",
        ItemStatus.Funded or ItemStatus.Sent => "pending_actions",
        ItemStatus.Accepted => "check_circle",
        ItemStatus.Rejected => "report",
        _ => "help"
    };

    /// <summary>Material Symbols icon for each clothing type.</summary>
    public static string TypeIcon(string key) => key switch
    {
        "shoes" or "socks" => "steps",
        "jacket" or "sweater" => "checkroom",
        "uniform" => "school",
        "pyjamas" => "bedtime",
        _ => "apparel"
    };

    public static string Method(Method m, bool en) => m switch
    {
        Data.Method.Money => en ? "Give the money" : "تبرّع بالمبلغ",
        Data.Method.Store => en ? "Buy from a partner store" : "الشراء من متجر مشارك",
        Data.Method.Self => en ? "Buy it yourself" : "أشتريها بنفسي",
        _ => m.ToString()
    };

    /// <summary>Amman time, for display.</summary>
    public static string Time(DateTime? utc)
    {
        if (utc is null) return "";
        TimeZoneInfo? tz = null;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"); } catch { }
        var local = tz is null ? utc.Value.AddHours(3) : TimeZoneInfo.ConvertTimeFromUtc(utc.Value, tz);
        return local.ToString("yyyy-MM-dd HH:mm");
    }
}
