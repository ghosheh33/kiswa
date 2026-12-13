namespace Kiswa.Services;

/// <summary>Checks for the height and weight a charity writes for a child.</summary>
public static class ChildInfo
{
    public static string? Check(Lang L, int? height, double? weight)
    {
        if (height is not null && height is < 40 or > 220) return L.T("الطول بالسنتيمتر بين 40 و220.", "Height in cm, between 40 and 220.");
        if (weight is not null && (weight < 3 || weight > 200)) return L.T("الوزن بالكيلوغرام بين 3 و200.", "Weight in kg, between 3 and 200.");
        return null;
    }
}
