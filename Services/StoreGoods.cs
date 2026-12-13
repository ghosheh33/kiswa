using Kiswa.Data;

namespace Kiswa.Services;

/// <summary>What a store sells: the general categories, plus "other" in the store's own words.</summary>
public static class StoreGoods
{
    public const int OtherMax = 100;

    /// <summary>Cleans the picked categories and the "other" text. Returns an error when nothing is picked or "other" has no words.</summary>
    public static (string Sells, string? Other, string? Error) Read(Lang L, IEnumerable<string>? picked, string? other)
    {
        var sells = (picked ?? Enumerable.Empty<string>()).Where(k => Labels.Category(k) is not null).Distinct().ToList();
        var text = Pieces.Clean(other, OtherMax);
        if (text is not null && !sells.Contains(Labels.Other)) sells.Add(Labels.Other);
        if (sells.Count == 0) return ("", null, L.T("اختر ما يبيعه المتجر.", "Pick what the store sells."));
        if (sells.Contains(Labels.Other) && text is null) return ("", null, L.T("اكتب ما يبيعه المتجر في خانة «أخرى».", "Write what the store sells in the Other box."));
        return (string.Join(",", sells), text, null);
    }
}
