using CmuExplore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Common.Access;

public static class NotificationCleanup
{
    /// <summary>
    /// Marks for deletion the notifications created by these comments or shares (their <c>source_id</c>), so undoing
    /// an action removes exactly its notification. Saved with the caller's other changes.
    /// </summary>
    public static async Task RemoveFromSourcesAsync(this IApplicationDbContext db, IReadOnlyCollection<string> sourceIds,
        CancellationToken cancellationToken)
    {
        if (sourceIds.Count == 0)
            return;
        var notifications = await db.Notifications.Where(n => n.SourceId != null && sourceIds.Contains(n.SourceId))
            .ToListAsync(cancellationToken);
        db.Notifications.RemoveRange(notifications);
    }
}
