using Kiswa.Data;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Services;

public static class Pledges
{
    /// <summary>How long a donor's reservation is held before the items go back to other donors.</summary>
    public static readonly TimeSpan HoldFor = TimeSpan.FromDays(7);

    /// <summary>When a hold that starts now ends: after HoldFor, but never after the campaign's last day, so donors deliver in time.</summary>
    public static DateTime HoldUntil(Drive? drive)
    {
        var until = DateTime.UtcNow + HoldFor;
        return drive is not null && drive.Deadline < until ? drive.Deadline : until;
    }

    /// <summary>Donors can take pieces while the child's campaign is open (children from before campaigns had dates always can).</summary>
    public static bool Open(Child c) => c.Drive is null || c.Drive.IsOpen(Labels.Today());

    /// <summary>
    /// Gives back items that a donor reserved but never moved forward, once the hold has run out, and pieces that failed
    /// the check and were never exchanged in the fresh hold given at the rejection.
    /// Items that were paid for, sent by a store or accepted are never released here, nor a rejected piece of a money
    /// pledge: the charity bought that one with the donor's money and exchanges it itself.
    /// </summary>
    public static async Task<int> ReleaseExpiredAsync(AppDb db)
    {
        var now = DateTime.UtcNow;
        var expired = await db.Items
            .Where(i => i.Pledge != null && i.Pledge.ExpiresAt < now
                && (i.Status == ItemStatus.Reserved || (i.Status == ItemStatus.Rejected && i.Pledge.Method != Method.Money)))
            .ToListAsync();
        foreach (var i in expired) { i.Status = ItemStatus.Available; i.PledgeId = null; i.RejectReason = null; }
        if (expired.Count > 0) await db.SaveChangesAsync();
        return expired.Count;
    }

    /// <summary>
    /// Reserves each requested item only if it is still available, one statement per item,
    /// so two donors can never reserve the same piece. Returns the ids actually reserved.
    /// </summary>
    public static async Task<List<int>> ReserveAsync(AppDb db, int pledgeId, int childId, IEnumerable<int> itemIds)
    {
        var won = new List<int>();
        foreach (var id in itemIds.Distinct())
        {
            var n = await db.Items
                .Where(i => i.Id == id && i.ChildId == childId && i.Status == ItemStatus.Available)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.Status, ItemStatus.Reserved)
                    .SetProperty(i => i.PledgeId, pledgeId)
                    .SetProperty(i => i.RejectReason, (string?)null));
            if (n == 1) won.Add(id);
        }
        return won;
    }
}
