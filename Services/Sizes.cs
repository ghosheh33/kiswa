using System.Text.RegularExpressions;
using Kiswa.Data;

namespace Kiswa.Services;

/// <summary>
/// Suggested clothing sizes. Tops and trousers follow the child's height (the usual European children's sizes);
/// shoes can't be told from height, so they get no suggestion. A suggestion only fills an empty box: the charity can always change it.
/// </summary>
public static class Sizes
{
    /// <summary>Largest height in cm for each size.</summary>
    public static readonly (int MaxCm, string Size)[] ByHeight =
    {
        (86, "18M"), (92, "2Y"), (98, "3Y"), (104, "4Y"), (110, "5Y"), (116, "6Y"), (122, "7Y"), (128, "8Y"), (134, "9Y"),
        (140, "10Y"), (146, "11Y"), (152, "12Y"), (158, "13Y"), (164, "14Y"), (170, "S"), (176, "M"), (182, "L"), (999, "XL"),
    };

    public static string? ForHeight(int? cm) => cm is null ? null : ByHeight.First(x => cm <= x.MaxCm).Size;

    /// <summary>The suggested size for a type of piece, or null when height can't tell (shoes, socks).</summary>
    public static string? Suggest(string type, int? cm) =>
        Labels.Type(type) is { SizeFrom: "shirt" or "pants" } ? ForHeight(cm) : null;

    /// <summary>One size up, for the next campaign's clothing: 9Y → 10Y, EU 33 → EU 34. Other sizes stay as they are.</summary>
    public static string Next(string size)
    {
        var y = Regex.Match(size, @"^(\d+)\s*Y$", RegexOptions.IgnoreCase);
        if (y.Success) return $"{int.Parse(y.Groups[1].Value) + 1}Y";
        var eu = Regex.Match(size, @"^EU\s*(\d+)$", RegexOptions.IgnoreCase);
        if (eu.Success) return $"EU {int.Parse(eu.Groups[1].Value) + 1}";
        return size;
    }

    /// <summary>The height table as JSON for the forms' script.</summary>
    public static string Json => System.Text.Json.JsonSerializer.Serialize(ByHeight.Select(x => new[] { x.MaxCm.ToString(), x.Size }));
}
