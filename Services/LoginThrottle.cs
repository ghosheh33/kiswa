using System.Collections.Concurrent;

namespace Kiswa.Services;

/// <summary>
/// Stops password guessing: after MaxFailures wrong tries on one account code, that code is locked for LockFor.
/// Each attempt takes its slot before the password is checked, so guesses sent at the same moment are counted too.
/// Kept in memory: a restart clears it, which is fine for slowing guessing down.
/// </summary>
public class LoginThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockFor = TimeSpan.FromMinutes(15);

    record Window(DateTime Started, int Count);
    readonly ConcurrentDictionary<string, Window> attempts = new();

    /// <summary>Takes an attempt for this code. False when the code is locked; the password must not be checked then.</summary>
    public bool TryAttempt(string code)
    {
        var now = DateTime.UtcNow;
        var w = attempts.AddOrUpdate(code, _ => new Window(now, 1),
            (_, old) => now - old.Started > LockFor ? new Window(now, 1) : old with { Count = old.Count + 1 });
        return w.Count <= MaxFailures;
    }

    /// <summary>A right password clears the count, so a few typos never lock anyone out later.</summary>
    public void Succeeded(string code) => attempts.TryRemove(code, out _);
}
