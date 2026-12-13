using Kiswa.Data;
using Kiswa.Services;

namespace Kiswa.Pages.AdminArea;

/// <summary>Shared checks for the forms that add a charity or a store.</summary>
public static class Orgs
{
    public const int MinPassword = 8;

    /// <summary>Next account code after the highest one in use, e.g. C3 after C2.</summary>
    public static string NextCode(string prefix, IEnumerable<string> codes)
    {
        var max = codes.Select(c => int.TryParse(c.AsSpan(prefix.Length), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return prefix + (max + 1);
    }

    public static List<string> Check(Lang L, string? name, string? area, string? password)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name)) errors.Add(L.T("اكتب الاسم بالعربية.", "Type the Arabic name."));
        if (string.IsNullOrWhiteSpace(area)) errors.Add(L.T("اكتب المنطقة.", "Type the area."));
        if ((password ?? "").Length < MinPassword) errors.Add(L.T($"كلمة المرور {MinPassword} أحرف على الأقل.", $"The password needs at least {MinPassword} characters."));
        return errors;
    }
}
