using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using CmuExplore.Infrastructure.Persistence;

namespace CmuExplore.API.IntegrationTests.Infrastructure;

/// <summary>Builders for test rows with unique ids, so tests never collide with each other or with the seed.</summary>
public static class TestData
{
    public static readonly DateTime Now = DateTime.UtcNow;

    public static string Id(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 21, 64)];

    public static User User() => Domain.Entities.User.Create(Id("u"), $"{Guid.NewGuid():N}@example.com", "Test", "User", Now);

    public static Post Post(User owner, Visibility status = Visibility.Public, string? groupId = null) =>
        Domain.Entities.Post.Create(Id("p"), owner.Id, "caption", "#test", status, DateOnly.FromDateTime(Now), Now, groupId);

    public static Event Event(User owner) => Domain.Entities.Event.Create(Id("e"), owner.Id, new EventDetails(
        "Title", DateOnly.FromDateTime(Now), new TimeOnly(10, 0), DateOnly.FromDateTime(Now), new TimeOnly(12, 0),
        "Somewhere", "#test", 0, "", Visibility.Public, ""), Now);

    public static Group Group(User host, params string[] members) =>
        Domain.Entities.Group.Create(Id("g"), "Group", host.Id, GroupPrivacy.Public, "", "", Now, members);

    public static Notification PostNotification(string postId, User actor, params User[] recipients) =>
        Notification.ForPost(Id("n"), postId, new NotificationDetails("liked", actor.Id, null, "Public",
            recipients.Select(r => r.Id)), Now);

    public static Notification EventNotification(string eventId, User actor, params User[] recipients) =>
        Notification.ForEvent(Id("n"), eventId, new NotificationDetails("created", actor.Id, null, "Public",
            recipients.Select(r => r.Id)), Now);

    public static async Task SaveAsync(this ApplicationDbContext db, params object[] entities)
    {
        db.AddRange(entities);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }
}
