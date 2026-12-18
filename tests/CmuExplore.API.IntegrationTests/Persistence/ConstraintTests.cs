using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Entities;
using CmuExplore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CmuExplore.API.IntegrationTests.Persistence;

/// <summary>The database refuses bad data even when application code is bypassed.</summary>
[Collection(PostgresCollection.Name)]
public class ConstraintTests(PostgresApiFactory factory)
{
    private async Task<string> SqlStateOfAsync(Func<ApplicationDbContext, Task> action)
    {
        await using var db = factory.CreateDbContext();
        var error = await Assert.ThrowsAnyAsync<Exception>(() => action(db));
        var postgres = error as PostgresException ?? error.InnerException as PostgresException;
        Assert.NotNull(postgres);
        return postgres.SqlState;
    }

    private static async Task<User> SavedUserAsync(ApplicationDbContext db)
    {
        var user = TestData.User();
        await db.SaveAsync(user);
        return user;
    }

    [Fact]
    public async Task PostStatus_MustBeAKnownVisibility()
    {
        var state = await SqlStateOfAsync(async db =>
        {
            var post = TestData.Post(await SavedUserAsync(db));
            await db.SaveAsync(post);
            await db.Database.ExecuteSqlRawAsync("UPDATE posts SET status = 'Everyone' WHERE id = {0}", post.Id);
        });

        Assert.Equal(PostgresErrorCodes.CheckViolation, state);
    }

    [Fact]
    public async Task Notification_MustPointAtExactlyOnePostOrEvent()
    {
        var state = await SqlStateOfAsync(async db =>
        {
            var user = await SavedUserAsync(db);
            var post = TestData.Post(user);
            var e = TestData.Event(user);
            await db.SaveAsync(post, e);
            var notification = TestData.PostNotification(post.Id, user);
            await db.SaveAsync(notification);
            await db.Database.ExecuteSqlRawAsync("UPDATE notifications SET event_id = {0} WHERE id = {1}", e.Id, notification.Id);
        });

        Assert.Equal(PostgresErrorCodes.CheckViolation, state);
    }

    [Fact]
    public async Task Notification_ForAMissingPost_IsRefused()
    {
        var state = await SqlStateOfAsync(async db =>
            await db.SaveAsync(TestData.PostNotification("no-such-post", await SavedUserAsync(db))));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, state);
    }

    [Fact]
    public async Task MessageNotification_IsUniquePerSenderAndReceiver()
    {
        var state = await SqlStateOfAsync(async db =>
        {
            var (a, b) = (await SavedUserAsync(db), await SavedUserAsync(db));
            var chat = Conversation.StartDirect(TestData.Id("c"), a.Id, b.Id, TestData.Now);
            await db.SaveAsync(chat);
            await db.SaveAsync(MessageNotification.Create(TestData.Id("mn"), chat.Id, a.Id, b.Id, "1", TestData.Now));
            await db.SaveAsync(MessageNotification.Create(TestData.Id("mn"), chat.Id, a.Id, b.Id, "2", TestData.Now));
        });

        Assert.Equal(PostgresErrorCodes.UniqueViolation, state);
    }

    [Fact]
    public async Task AGroup_HasAtMostOneChat()
    {
        var state = await SqlStateOfAsync(async db =>
        {
            var host = await SavedUserAsync(db);
            var group = TestData.Group(host);
            await db.SaveAsync(group);
            await db.SaveAsync(Conversation.StartGroup(TestData.Id("gc"), group.Id, [host.Id], TestData.Now));
            await db.SaveAsync(Conversation.StartGroup(TestData.Id("gc"), group.Id, [host.Id], TestData.Now));
        });

        Assert.Equal(PostgresErrorCodes.UniqueViolation, state);
    }

    [Fact]
    public async Task UserEmail_IsUnique()
    {
        var state = await SqlStateOfAsync(async db =>
        {
            var email = $"{Guid.NewGuid():N}@example.com";
            await db.SaveAsync(User.Create(TestData.Id("u"), email, "A", "B", TestData.Now));
            await db.SaveAsync(User.Create(TestData.Id("u"), email.ToUpperInvariant(), "A", "B", TestData.Now));
        });

        Assert.Equal(PostgresErrorCodes.UniqueViolation, state);
    }
}
