using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using CmuExplore.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Infrastructure.Persistence;

/// <summary>
/// The PostgreSQL database (BACKEND_PLAN.md §6). The frontend's nested lists (likes, comments, members, messages …)
/// are tables here; deletes cascade in the database, as the browser store did by hand.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostComment> PostComments => Set<PostComment>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ChatMessage> Messages => Set<ChatMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<MessageNotification> MessageNotifications => Set<MessageNotification>();
    public DbSet<GroupMessageNotification> GroupMessageNotifications => Set<GroupMessageNotification>();
    public DbSet<StoredFile> Files => Set<StoredFile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // PostgreSQL "timestamp with time zone" only accepts UTC values; normalise every DateTime on the way in and out.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }
}
