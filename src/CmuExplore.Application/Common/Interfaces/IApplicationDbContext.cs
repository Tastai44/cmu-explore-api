using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Common.Interfaces;

/// <summary>The database as the use cases see it. Implemented by Infrastructure's <c>ApplicationDbContext</c>.</summary>
public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Post> Posts { get; }
    DbSet<PostComment> PostComments { get; }
    DbSet<Event> Events { get; }
    DbSet<Group> Groups { get; }
    DbSet<Conversation> Conversations { get; }
    DbSet<ChatMessage> Messages { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<MessageNotification> MessageNotifications { get; }
    DbSet<GroupMessageNotification> GroupMessageNotifications { get; }
    DbSet<StoredFile> Files { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Tracked entities, e.g. to forget a failed insert before reloading (UserService.EnsureProfileAsync).</summary>
    Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker ChangeTracker { get; }
}
