using System.Text;
using System.Text.RegularExpressions;
using Kiswa.Data;

namespace Kiswa.Services;

/// <summary>
/// Warm reminders for donors who still hold pieces for a child.
/// They speak about the child waiting, never about the donor failing, and always say how long the hold has left.
/// </summary>
public static class Reminders
{
    /// <summary>A pledge needs a reminder while it still holds pieces nobody has started on.</summary>
    public static bool Due(Pledge p) =>
        p.CancelledAt is null && p.Items.Any(i => i.Status == ItemStatus.Reserved);

    /// <summary>Within this window the reminder is shown as urgent.</summary>
    public static readonly TimeSpan Soon = TimeSpan.FromDays(2);

    public static bool Urgent(Pledge p) => Due(p) && p.ExpiresAt - DateTime.UtcNow <= Soon;

    static string Thing(Campaign c, bool en) => c switch
    {
        Campaign.Eid => en ? "Eid clothes" : "كسوة العيد",
        Campaign.Winter => en ? "winter clothes" : "ملابس الشتاء",
        Campaign.School => en ? "school clothes" : "ملابس المدرسة",
        _ => en ? "clothes" : "الكسوة"
    };

    /// <summary>Time left on the hold, in words.</summary>
    public static string Left(Pledge p, bool en)
    {
        var left = p.ExpiresAt - DateTime.UtcNow;
        if (left <= TimeSpan.Zero) return en ? "less than an hour" : "أقل من ساعة";
        if (left.TotalHours < 24)
        {
            var h = Math.Max(1, (int)Math.Ceiling(left.TotalHours));
            return en ? (h == 1 ? "1 hour" : $"{h} hours") : h switch { 1 => "ساعة واحدة", 2 => "ساعتان", <= 10 => $"{h} ساعات", _ => $"{h} ساعة" };
        }
        var d = (int)Math.Ceiling(left.TotalDays);
        return en ? (d == 1 ? "1 day" : $"{d} days") : d switch { 1 => "يوم واحد", 2 => "يومان", <= 10 => $"{d} أيام", _ => $"{d} يوماً" };
    }

    /// <summary>One-line headline for the reminder card.</summary>
    public static string Headline(Pledge p, bool en)
    {
        var girl = p.Child.Gender == Gender.Girl;
        return en
            ? $"{p.Child.Code} is still waiting for the {Thing(p.Child.Campaign, true)} you promised"
            : girl
                ? $"الطفلة {p.Child.Code} ما زالت تنتظر {Thing(p.Child.Campaign, false)} التي وعدتها بها"
                : $"الطفل {p.Child.Code} ما زال ينتظر {Thing(p.Child.Campaign, false)} التي وعدته بها";
    }

    /// <summary>The full message, for the page, a browser notification, a calendar alarm or WhatsApp.</summary>
    public static string Message(Pledge p, bool en, string? link = null, string? name = null)
    {
        var girl = p.Child.Gender == Gender.Girl;
        name = (name ?? p.DonorName).Trim();
        var sb = new StringBuilder();
        if (en)
        {
            sb.Append($"{name}, {Headline(p, true)} 🤍 ");
            sb.Append($"Your hold ends in {Left(p, true)}. ");
            sb.Append($"The smile on the day {(girl ? "she" : "he")} wears them starts with you.");
            if (link is not null) sb.Append($" Follow it here: {link}");
        }
        else
        {
            sb.Append($"{name}، {Headline(p, false)} 🤍 ");
            sb.Append($"بقي على انتهاء حجز القطع {Left(p, false)}. ");
            sb.Append(girl ? "فرحتها يوم تلبسها تبدأ بخطوتك." : "فرحته يوم يلبسها تبدأ بخطوتك.");
            if (link is not null) sb.Append($" تابعها من هنا: {link}");
        }
        return sb.ToString();
    }

    /// <summary>A wa.me link with the message filled in, or null when the phone isn't a usable number.</summary>
    public static string? WhatsApp(string phone, string message)
    {
        var digits = Regex.Replace(phone, @"[^0-9]", "");
        if (digits.StartsWith("00")) digits = digits[2..];
        else if (digits.Length == 10) digits = "1" + digits; // US numbers without the country code
        if (digits.Length < 10 || digits.Length > 15) return null;
        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(message)}";
    }

    /// <summary>A calendar file with two alarms: a day before the hold ends, and two hours before.</summary>
    public static string Calendar(Pledge p, bool en, string link, string? name = null)
    {
        static string Esc(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");
        var end = p.ExpiresAt;
        var start = end.AddHours(-1);
        var title = en ? $"Kiswa: {p.Child.Code} is waiting for you 🤍" : $"كسوة: {p.Child.Code} بانتظارك 🤍";
        var body = Message(p, en, link, name);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
        var lines = new[]
        {
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Kiswa//Reminder//EN", "CALSCALE:GREGORIAN", "METHOD:PUBLISH",
            "BEGIN:VEVENT",
            $"UID:kiswa-{p.Code}@kiswa",
            $"DTSTAMP:{stamp}",
            $"DTSTART:{start:yyyyMMdd'T'HHmmss'Z'}",
            $"DTEND:{end:yyyyMMdd'T'HHmmss'Z'}",
            $"SUMMARY:{Esc(title)}",
            $"DESCRIPTION:{Esc(body)}",
            $"URL:{link}",
            "BEGIN:VALARM", "ACTION:DISPLAY", "TRIGGER:-PT23H", $"DESCRIPTION:{Esc(title)}", "END:VALARM",
            "BEGIN:VALARM", "ACTION:DISPLAY", "TRIGGER:-PT1H", $"DESCRIPTION:{Esc(title)}", "END:VALARM",
            "END:VEVENT", "END:VCALENDAR"
        };
        return string.Join("\r\n", lines) + "\r\n";
    }
}
