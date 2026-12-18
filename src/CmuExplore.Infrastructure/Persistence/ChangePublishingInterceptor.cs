using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using T = CmuExplore.Application.Common.Interfaces.ChangeTables;

namespace CmuExplore.Infrastructure.Persistence;

/// <summary>
/// After every successful save, publishes the frontend tables it touched, including those the database's cascades
/// reach (deleting a group also removes its posts and chat). One instance per DbContext.
/// </summary>
public sealed class ChangePublishingInterceptor(IChangePublisher publisher, ILogger<ChangePublishingInterceptor> logger)
    : SaveChangesInterceptor
{
    private HashSet<string> _pending = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        await PublishAsync(cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        PublishAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending = [];

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending = [];
        return Task.CompletedTask;
    }

    private void Collect(DbContext? context)
    {
        if (context is null)
            return;
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                _pending.UnionWith(TablesFor(entry, context));
        }
    }

    private async Task PublishAsync(CancellationToken cancellationToken)
    {
        var tables = _pending;
        _pending = [];
        if (tables.Count == 0)
            return;
        try
        {
            await publisher.PublishAsync(tables, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The write succeeded; clients fall back to their next re-fetch.
            logger.LogWarning(ex, "Couldn't publish changes to {Tables}.", string.Join(", ", tables));
        }
    }

    private static IEnumerable<string> TablesFor(EntityEntry entry, DbContext context)
    {
        var deleted = entry.State == EntityState.Deleted;
        return entry.Entity switch
        {
            User or Friendship or SavedPost => [T.Users],
            // A post's deletion cascades to its notifications and saved-post entries.
            Post => deleted ? [T.Posts, T.Notifications, T.Users] : [T.Posts],
            PostLike or PostComment or PostShare or PostReport or PostParticipant => [T.Posts],
            Event => deleted ? [T.Events, T.Notifications] : [T.Events],
            EventInterest or EventShare or EventReport or EventParticipant => [T.Events],
            // A group's deletion cascades to its posts (and their notifications), chat and chat badges.
            Group => deleted ? [T.Groups, T.Posts, T.Notifications, T.Users, T.GroupMessages, T.GroupMessageNotifications] : [T.Groups],
            GroupMember => [T.Groups],
            Conversation c => [ChatTable(c)],
            ChatMessage m => [m.ReceiverId is null ? T.GroupMessages : T.Messages],
            ConversationParticipant p => ChatTables(p.ConversationId, context),
            Notification or NotificationRecipient => [T.Notifications],
            MessageNotification => [T.MessageNotifications],
            GroupMessageNotification or GroupMessageNotificationRecipient => [T.GroupMessageNotifications],
            StoredFile => [T.Files],
            _ => [],
        };
    }

    private static string ChatTable(Conversation c) => c.GroupId is null ? T.Messages : T.GroupMessages;

    private static string[] ChatTables(string conversationId, DbContext context) =>
        context.ChangeTracker.Entries<Conversation>().FirstOrDefault(e => e.Entity.Id == conversationId)?.Entity is { } c
            ? [ChatTable(c)]
            : [T.Messages, T.GroupMessages];
}

/// <summary>Used when nothing listens (tools, the seeder outside the web app).</summary>
public sealed class NullChangePublisher : IChangePublisher
{
    public Task PublishAsync(IReadOnlyCollection<string> tables, CancellationToken cancellationToken) => Task.CompletedTask;
}
