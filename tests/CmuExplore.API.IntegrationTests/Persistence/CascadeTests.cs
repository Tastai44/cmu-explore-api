using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Entities;
using CmuExplore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CmuExplore.API.IntegrationTests.Persistence;

/// <summary>
/// Deletes cascade in the database, as the browser store did by hand (BACKEND_PLAN.md §6). Each test deletes with
/// <c>ExecuteDeleteAsync</c>, which sends one DELETE and loads nothing, so only the database's ON DELETE rules act.
/// </summary>
[Collection(PostgresCollection.Name)]
public class CascadeTests(PostgresApiFactory factory)
{
    [Fact]
    public async Task DeletingAPost_RemovesItsLikesCommentsSharesReportsParticipantsSavesAndNotifications()
    {
        await using var db = factory.CreateDbContext();
        var (owner, fan) = (TestData.User(), TestData.User());
        var post = TestData.Post(owner);
        post.AddLike(fan.Id, TestData.Now);
        post.AddComment(TestData.Id("c"), fan.Id, "nice", TestData.Now);
        post.AddShare(TestData.Id("s"), fan.Id, owner.Id, "Friend", fan.Id, TestData.Now);
        post.AddReport(TestData.Id("r"), fan.Id, "spam", TestData.Now);
        var notification = TestData.PostNotification(post.Id, fan, owner);
        await db.SaveAsync(owner, fan, post);
        await db.SaveAsync(notification, new SavedPost(fan.Id, post.Id, TestData.Now));
        var untouched = TestData.Post(owner);
        await db.SaveAsync(untouched);

        await db.Posts.Where(p => p.Id == post.Id).ExecuteDeleteAsync();

        Assert.Equal(0, await CountAsync(db, "post_likes", "post_id", post.Id));
        Assert.Equal(0, await CountAsync(db, "post_comments", "post_id", post.Id));
        Assert.Equal(0, await CountAsync(db, "post_shares", "post_id", post.Id));
        Assert.Equal(0, await CountAsync(db, "post_reports", "post_id", post.Id));
        Assert.Equal(0, await CountAsync(db, "post_participants", "post_id", post.Id));
        Assert.Equal(0, await CountAsync(db, "saved_posts", "post_id", post.Id));
        Assert.Equal(0, await CountAsync(db, "notifications", "id", notification.Id));
        Assert.Equal(0, await CountAsync(db, "notification_recipients", "notification_id", notification.Id));
        // Only that post went: the users and the owner's other post stay.
        Assert.True(await db.Posts.AnyAsync(p => p.Id == untouched.Id));
        Assert.Equal(2, await db.Users.CountAsync(u => u.Id == owner.Id || u.Id == fan.Id));
    }

    [Fact]
    public async Task DeletingAnEvent_RemovesItsInterestsSharesReportsParticipantsAndNotifications()
    {
        await using var db = factory.CreateDbContext();
        var (owner, fan) = (TestData.User(), TestData.User());
        var e = TestData.Event(owner);
        e.AddInterest(fan.Id, TestData.Now);
        e.AddShare(TestData.Id("s"), fan.Id, owner.Id, "Friend", fan.Id, TestData.Now);
        e.AddReport(TestData.Id("r"), fan.Id, "spam", TestData.Now);
        var notification = TestData.EventNotification(e.Id, owner, fan);
        await db.SaveAsync(owner, fan, e);
        await db.SaveAsync(notification);

        await db.Events.Where(x => x.Id == e.Id).ExecuteDeleteAsync();

        Assert.Equal(0, await CountAsync(db, "event_interests", "event_id", e.Id));
        Assert.Equal(0, await CountAsync(db, "event_shares", "event_id", e.Id));
        Assert.Equal(0, await CountAsync(db, "event_reports", "event_id", e.Id));
        Assert.Equal(0, await CountAsync(db, "event_participants", "event_id", e.Id));
        Assert.Equal(0, await CountAsync(db, "notifications", "id", notification.Id));
    }

    [Fact]
    public async Task DeletingAGroup_RemovesItsMembersPostsTheirNotificationsItsChatAndChatNotifications()
    {
        await using var db = factory.CreateDbContext();
        var (host, member) = (TestData.User(), TestData.User());
        var group = TestData.Group(host, member.Id);
        var groupPost = TestData.Post(host, groupId: group.Id);
        groupPost.AddLike(member.Id, TestData.Now);
        var postNotification = TestData.PostNotification(groupPost.Id, host, member);
        var chat = Conversation.StartGroup(TestData.Id("gc"), group.Id, [host.Id, member.Id], TestData.Now);
        chat.AddMessage(host.Id, null, "welcome", "", [], TestData.Now);
        var chatNotification = GroupMessageNotification.Create(TestData.Id("gmn"), chat.Id, group.Id, host.Id,
            [member.Id], "welcome", TestData.Now);
        var hostsOtherPost = TestData.Post(host);
        await db.SaveAsync(host, member, group);
        await db.SaveAsync(groupPost, hostsOtherPost, chat);
        await db.SaveAsync(postNotification, chatNotification, new SavedPost(member.Id, groupPost.Id, TestData.Now));

        await db.Groups.Where(g => g.Id == group.Id).ExecuteDeleteAsync();

        Assert.Equal(0, await CountAsync(db, "group_members", "group_id", group.Id));
        Assert.Equal(0, await CountAsync(db, "posts", "group_id", group.Id));
        Assert.Equal(0, await CountAsync(db, "post_likes", "post_id", groupPost.Id));
        Assert.Equal(0, await CountAsync(db, "saved_posts", "post_id", groupPost.Id));
        Assert.Equal(0, await CountAsync(db, "notifications", "id", postNotification.Id));
        Assert.Equal(0, await CountAsync(db, "conversations", "id", chat.Id));
        Assert.Equal(0, await CountAsync(db, "messages", "conversation_id", chat.Id));
        Assert.Equal(0, await CountAsync(db, "group_message_notifications", "id", chatNotification.Id));
        Assert.Equal(0, await CountAsync(db, "group_message_notification_recipients", "notification_id", chatNotification.Id));
        Assert.True(await db.Posts.AnyAsync(p => p.Id == hostsOtherPost.Id)); // posts outside the group stay
    }

    [Fact]
    public async Task DeletingAConversation_RemovesItsParticipantsMessagesAndMessageNotifications()
    {
        await using var db = factory.CreateDbContext();
        var (a, b) = (TestData.User(), TestData.User());
        var chat = Conversation.StartDirect(TestData.Id("c"), a.Id, b.Id, TestData.Now);
        chat.AddMessage(a.Id, b.Id, "hi", "", [], TestData.Now);
        var badge = MessageNotification.Create(TestData.Id("mn"), chat.Id, a.Id, b.Id, "hi", TestData.Now);
        await db.SaveAsync(a, b, chat);
        await db.SaveAsync(badge);

        await db.Conversations.Where(c => c.Id == chat.Id).ExecuteDeleteAsync();

        Assert.Equal(0, await CountAsync(db, "conversation_participants", "conversation_id", chat.Id));
        Assert.Equal(0, await CountAsync(db, "messages", "conversation_id", chat.Id));
        Assert.Equal(0, await CountAsync(db, "message_notifications", "id", badge.Id));
    }

    [Fact]
    public async Task DeletingAComment_DoesNotTouchThePost()
    {
        await using var db = factory.CreateDbContext();
        var owner = TestData.User();
        var post = TestData.Post(owner);
        var comment = post.AddComment(TestData.Id("c"), owner.Id, "first", TestData.Now);
        await db.SaveAsync(owner, post);

        await db.PostComments.Where(c => c.Id == comment.Id).ExecuteDeleteAsync();

        Assert.True(await db.Posts.AnyAsync(p => p.Id == post.Id));
    }

    [Fact]
    public async Task AUserWithContent_CannotBeDeleted()
    {
        await using var db = factory.CreateDbContext();
        var owner = TestData.User();
        await db.SaveAsync(owner, TestData.Post(owner));

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Users.Where(u => u.Id == owner.Id).ExecuteDeleteAsync());

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    /// <summary>Counts rows with raw SQL, so EF Core's model can't hide anything. Table and column names are constants.</summary>
    private static async Task<int> CountAsync(ApplicationDbContext db, string table, string column, string value)
    {
        var sql = "SELECT count(*)::int AS \"Value\" FROM " + table + " WHERE " + column + " = {0}";
        return await db.Database.SqlQueryRaw<int>(sql, value).SingleAsync();
    }
}
