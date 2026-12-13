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

    /// <summary>Checks the name and area, and the password too unless it's null (editing, not adding).</summary>
    public static List<string> Check(Lang L, string? name, string? area, string? password)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name)) errors.Add(L.T("اكتب الاسم بالعربية.", "Type the Arabic name."));
        if (string.IsNullOrWhiteSpace(area)) errors.Add(L.T("اكتب المنطقة.", "Type the area."));
        if (password is not null && PasswordError(L, password) is { } e) errors.Add(e);
        return errors;
    }

    public static string? PasswordError(Lang L, string? password) =>
        (password ?? "").Length < MinPassword ? L.T($"كلمة المرور {MinPassword} أحرف على الأقل.", $"The password needs at least {MinPassword} characters.") : null;

    public static string? Message(Lang L, string? msg) => msg switch
    {
        "saved" => L.T("حُفظت البيانات.", "The details are saved."),
        "on" => L.T("عاد الحساب يعمل.", "The account is on again."),
        "off" => L.T("أُوقف الحساب: لا يستطيع الدخول، ولا يظهر للمتبرعين.", "The account is stopped: it can't sign in, and donors don't see it."),
        "password" => L.T("تغيّرت كلمة المرور. أعطها لصاحب الحساب، وقد أُغلقت جلساته المفتوحة.", "The password is changed. Give it to the account's owner; their open sessions are signed out."),
        _ => null
    };
}
