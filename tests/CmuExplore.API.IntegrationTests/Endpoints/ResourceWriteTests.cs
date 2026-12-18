using System.Net;
using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Phase 4: writes to events, groups, profiles, chats and notifications, and their §8 rules.</summary>
[Collection(PostgresCollection.Name)]
public class ResourceWriteTests(PostgresApiFactory factory) : WriteTestBase(factory)
{
    // ---- events ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Events_OwnerEdits_OwnerOrAdminDeletes_AndInterestIsYourOwn()
    {
        using var owner = As(Owner);
        var e = await (await owner.PostJsonAsync("/api/events", new
        {
            title = "Meetup", startDate = "2027-01-10", startTime = "18:00", endDate = "2027-01-10", endTime = "20:00",
            topic = "#meet", ageRage = 18, status = "Public", owner = Stranger.Id,
        })).ReadJsonAsync(HttpStatusCode.Created);
        var id = e.GetProperty("eventId").GetString();
        Assert.Equal(Owner.Id, e.GetProperty("owner").GetString());
        await owner.PostJsonAsync("/api/events", new
        {
            title = "Backwards", startDate = "2027-01-10", startTime = "18:00", endDate = "2027-01-09", endTime = "20:00", status = "Public",
        }).Is(HttpStatusCode.BadRequest);

        using var friend = As(Friend);
        await friend.PatchJsonAsync($"/api/events/{id}", new { title = "mine now" }).Is(HttpStatusCode.Forbidden);
        var edited = await (await owner.PatchJsonAsync($"/api/events/{id}", new { endTime = "21:30", interest = new[] { new { interestBy = Stranger.Id } } }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("21:30", edited.GetProperty("endTime").GetString());
        Assert.Equal("Meetup", edited.GetProperty("title").GetString());
        Assert.Equal(0, edited.GetProperty("interest").GetArrayLength());

        await friend.PostJsonAsync($"/api/events/{id}/interests", new { interestBy = Stranger.Id }).Is(HttpStatusCode.NoContent);
        Assert.Equal([Friend.Id], (await owner.GetJsonAsync($"/api/events/{id}")).GetProperty("interest").Strings("interestBy"));
        await owner.DeleteAsync($"/api/events/{id}/interests/{Friend.Id}").Is(HttpStatusCode.Forbidden);
        await friend.DeleteAsync($"/api/events/{id}/interests/{Friend.Id}").Is(HttpStatusCode.NoContent);

        await friend.DeleteAsync($"/api/events/{id}").Is(HttpStatusCode.Forbidden);
        using var admin = As(Admin);
        await admin.DeleteAsync($"/api/events/{id}").Is(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task EventReports_OnlyAdminsRemoveThem_AndDeletingAnEventRemovesItsNotifications()
    {
        var e = await SaveAsync(TestData.Event(Owner));
        await SaveAsync(TestData.EventNotification(e.Id, Friend, Owner));
        using var friend = As(Friend);
        var reportId = (await (await friend.PostJsonAsync($"/api/events/{e.Id}/reports", new { reason = "fake" }))
            .ReadJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString();

        using var owner = As(Owner);
        await owner.DeleteAsync($"/api/events/{e.Id}/reports/{reportId}").Is(HttpStatusCode.Forbidden);
        using var admin = As(Admin);
        await admin.DeleteAsync($"/api/events/{e.Id}/reports/{reportId}").Is(HttpStatusCode.NoContent);

        await owner.DeleteAsync($"/api/events/{e.Id}").Is(HttpStatusCode.NoContent);
        await using var db = Db();
        Assert.False(await db.Notifications.AnyAsync(n => n.EventId == e.Id));
    }

    // ---- groups ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Groups_OnlyTheHostEditsManagesMembersAndDeletes_AndTheHostAlwaysStays()
    {
        using var owner = As(Owner);
        var group = await (await owner.PostJsonAsync("/api/groups", new { groupName = "Chess", status = "Public", members = new[] { Friend.Id }, hostId = Stranger.Id }))
            .ReadJsonAsync(HttpStatusCode.Created);
        var id = group.GetProperty("gId").GetString();
        Assert.Equal(Owner.Id, group.GetProperty("hostId").GetString());
        Assert.Equal([Owner.Id, Friend.Id], group.GetProperty("members").Strings());
        await owner.PostJsonAsync("/api/groups", new { groupName = "x", status = "Public", members = new[] { "no-such-user" } })
            .Is(HttpStatusCode.BadRequest);

        using var friend = As(Friend);
        await friend.PatchJsonAsync($"/api/groups/{id}", new { groupName = "Mine" }).Is(HttpStatusCode.Forbidden);
        await friend.PostJsonAsync($"/api/groups/{id}/members", new { uids = new[] { Stranger.Id } }).Is(HttpStatusCode.Forbidden);
        await friend.DeleteAsync($"/api/groups/{id}/members/{Owner.Id}").Is(HttpStatusCode.Forbidden);
        await friend.DeleteAsync($"/api/groups/{id}").Is(HttpStatusCode.Forbidden);

        var patched = await (await owner.PatchJsonAsync($"/api/groups/{id}", new { status = "Private", members = new[] { Stranger.Id } }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Private", patched.GetProperty("status").GetString());
        Assert.Equal([Owner.Id, Stranger.Id], patched.GetProperty("members").Strings()); // host kept, Friend removed

        await owner.PostJsonAsync($"/api/groups/{id}/members", new { uids = new[] { Friend.Id } }).Is(HttpStatusCode.NoContent);
        await owner.DeleteAsync($"/api/groups/{id}/members/{Owner.Id}").Is(HttpStatusCode.NoContent); // no-op
        using var stranger = As(Stranger);
        await stranger.DeleteAsync($"/api/groups/{id}/members/{Stranger.Id}").Is(HttpStatusCode.NoContent); // leaving
        Assert.Equal([Owner.Id, Friend.Id], (await owner.GetJsonAsync($"/api/groups/{id}")).GetProperty("members").Strings());
    }

    [Fact]
    public async Task DeletingAGroup_RemovesItsPostsAndChat()
    {
        var group = await SaveAsync(TestData.Group(Owner, Friend.Id));
        var post = await SaveAsync(TestData.Post(Friend, Visibility.Public, group.Id));
        using var friend = As(Friend);
        await friend.PostJsonAsync($"/api/groups/{group.Id}/messages", new { participants = new[] { Owner.Id }, content = new { message = "hi" } })
            .Is(HttpStatusCode.OK);

        using var owner = As(Owner);
        await owner.DeleteAsync($"/api/groups/{group.Id}").Is(HttpStatusCode.NoContent);

        await owner.GetJsonAsync($"/api/posts/{post.Id}", HttpStatusCode.NotFound);
        await using var db = Db();
        Assert.False(await db.Conversations.AnyAsync(c => c.GroupId == group.Id));
    }

    // ---- profiles ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Profiles_YouEditOnlyYourOwn_AndNeverRoleEmailOrId()
    {
        using var stranger = As(Stranger);
        await stranger.PatchJsonAsync($"/api/users/{Owner.Id}", new { firstName = "Hacked" }).Is(HttpStatusCode.Forbidden);
        using var admin = As(Admin);
        await admin.PatchJsonAsync($"/api/users/{Owner.Id}", new { firstName = "Hacked" }).Is(HttpStatusCode.Forbidden);

        using var owner = As(Owner);
        var me = await (await owner.PatchJsonAsync($"/api/users/{Owner.Id}", new
        {
            firstName = "New", aboutMe = "hi", profilePhoto = "me.png", isActive = true,
            userRole = "admin", email = "taken@example.com", uid = "someone-else",
        })).ReadJsonAsync(HttpStatusCode.OK);

        Assert.Equal("New", me.GetProperty("firstName").GetString());
        Assert.Equal("User", me.GetProperty("lastName").GetString());
        Assert.Equal("me.png", me.GetProperty("profilePhoto").GetString());
        Assert.Equal("user", me.GetProperty("userRole").GetString());
        Assert.Equal(Owner.Email, me.GetProperty("email").GetString());
        Assert.Equal(Owner.Id, me.GetProperty("uid").GetString());
        await using var db = Db();
        Assert.Equal(UserRole.User, await db.Users.Where(u => u.Id == Owner.Id).Select(u => u.Role).SingleAsync());
    }

    [Fact]
    public async Task Friends_AreAddedAndRemovedOnBothSides_OnlyForYourself()
    {
        using var stranger = As(Stranger);
        await stranger.PostJsonAsync($"/api/users/{Owner.Id}/friends", new { friendId = Stranger.Id }).Is(HttpStatusCode.Forbidden);
        await stranger.PostJsonAsync($"/api/users/{Stranger.Id}/friends", new { friendId = Stranger.Id }).Is(HttpStatusCode.UnprocessableEntity);
        await stranger.PostJsonAsync($"/api/users/{Stranger.Id}/friends", new { friendId = "nobody-here" }).Is(HttpStatusCode.NotFound);

        await stranger.PostJsonAsync($"/api/users/{Stranger.Id}/friends", new { friendId = Owner.Id }).Is(HttpStatusCode.NoContent);
        using var owner = As(Owner);
        Assert.Contains(Stranger.Id, (await owner.GetJsonAsync($"/api/users/{Owner.Id}")).GetProperty("friendList").Strings("friendId"));

        await owner.DeleteAsync($"/api/users/{Stranger.Id}/friends/{Owner.Id}").Is(HttpStatusCode.Forbidden);
        await owner.DeleteAsync($"/api/users/{Owner.Id}/friends/{Stranger.Id}").Is(HttpStatusCode.NoContent);
        Assert.DoesNotContain(Owner.Id, (await stranger.GetJsonAsync($"/api/users/{Stranger.Id}")).GetProperty("friendList").Strings("friendId"));
    }

    [Fact]
    public async Task SavedPosts_AreYourOwn()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        await friend.PutAsync($"/api/users/{Owner.Id}/saved-posts/{post.Id}", null).Is(HttpStatusCode.Forbidden);
        await friend.PutAsync($"/api/users/{Friend.Id}/saved-posts/{post.Id}", null).Is(HttpStatusCode.NoContent);
        await friend.PutAsync($"/api/users/{Friend.Id}/saved-posts/{post.Id}", null).Is(HttpStatusCode.NoContent);
        Assert.Equal([post.Id], (await friend.GetJsonAsync($"/api/users/{Friend.Id}")).GetProperty("savedPosts").Strings("postId"));

        await friend.DeleteAsync($"/api/users/{Friend.Id}/saved-posts/{post.Id}").Is(HttpStatusCode.NoContent);
        Assert.Equal(0, (await friend.GetJsonAsync($"/api/users/{Friend.Id}")).GetProperty("savedPosts").GetArrayLength());
    }

    // ---- chats -------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task DirectMessages_AreSentAsTheCaller_IntoOneConversationPerPair()
    {
        using var owner = As(Owner);
        var first = await (await owner.PostJsonAsync("/api/conversations/direct/messages",
            new { senderId = Stranger.Id, receiverId = Friend.Id, content = new { message = "hey" } })).ReadJsonAsync(HttpStatusCode.OK);
        var id = first.GetProperty("conversationId").GetString();

        using var friend = As(Friend);
        var reply = await (await friend.PostJsonAsync("/api/conversations/direct/messages",
            new { receiverId = Owner.Id, content = new { message = "hi back", photoMessage = Array.Empty<string>(), emoji = "" } }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(id, reply.GetProperty("conversationId").GetString());

        var chat = await friend.GetJsonAsync($"/api/conversations/direct/{id}");
        Assert.Equal([Owner.Id, Friend.Id], chat.GetProperty("content").Strings("senderId"));
        Assert.Equal(Owner.Id, chat.GetProperty("senderId").GetString());

        using var stranger = As(Stranger);
        await stranger.GetJsonAsync($"/api/conversations/direct/{id}", HttpStatusCode.NotFound);
        await owner.PostJsonAsync("/api/conversations/direct/messages", new { receiverId = Owner.Id, content = new { message = "me" } })
            .Is(HttpStatusCode.BadRequest);
        await owner.PostJsonAsync("/api/conversations/direct/messages", new { receiverId = Friend.Id, content = new { message = "" } })
            .Is(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GroupChat_IsForMembers_AndOnlyTheHostAddsParticipants()
    {
        var group = await SaveAsync(TestData.Group(Owner, Friend.Id));
        using var stranger = As(Stranger);
        await stranger.PostJsonAsync($"/api/groups/{group.Id}/messages", new { content = new { message = "let me in" } })
            .Is(HttpStatusCode.Forbidden);

        using var friend = As(Friend);
        var sent = await (await friend.PostJsonAsync($"/api/groups/{group.Id}/messages",
            new { participants = new[] { Owner.Id, Stranger.Id }, content = new { message = "hello group" } })).ReadJsonAsync(HttpStatusCode.OK);
        var chat = await friend.GetJsonAsync($"/api/conversations/group/{sent.GetProperty("conversationId").GetString()}");
        Assert.Equal(new[] { Owner.Id, Friend.Id }.Order(StringComparer.Ordinal), chat.GetProperty("participants").Strings()); // not Stranger: not a member

        await friend.PostJsonAsync($"/api/groups/{group.Id}/messages/participants", new { uids = new[] { Stranger.Id } }).Is(HttpStatusCode.Forbidden);
        using var owner = As(Owner);
        await owner.PostJsonAsync($"/api/groups/{group.Id}/messages/participants", new { uids = new[] { Stranger.Id } }).Is(HttpStatusCode.NoContent);
        await stranger.GetJsonAsync($"/api/conversations/group/{sent.GetProperty("conversationId").GetString()}");
    }

    // ---- notifications -----------------------------------------------------------------------------------------------

    [Fact]
    public async Task Notifications_AreByTheCaller_MarkedOnlyByRecipients_AndDeletedOnlyByTheirAuthor()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        var noti = await (await friend.PostJsonAsync("/api/notifications", new
        {
            contentId = post.Id, actionMessage = "liked your post", actionBy = Stranger.Id,
            receiverId = new[] { Owner.Id, Friend.Id, "a-group-id" }, status = "Public",
        })).ReadJsonAsync(HttpStatusCode.Created);
        var id = noti.GetProperty("notiId").GetString();
        Assert.Equal(Friend.Id, noti.GetProperty("actionBy").GetString());
        Assert.Equal([Owner.Id], noti.GetProperty("receiverId").Strings()); // never yourself; non-users skipped

        await friend.PatchJsonAsync($"/api/notifications/{id}", new { isRead = true }).Is(HttpStatusCode.Forbidden);
        using var stranger = As(Stranger);
        await stranger.PatchJsonAsync($"/api/notifications/{id}", new { isRead = true }).Is(HttpStatusCode.NotFound);
        using var owner = As(Owner);
        var read = await (await owner.PatchJsonAsync($"/api/notifications/{id}", new { isRead = true })).ReadJsonAsync(HttpStatusCode.OK);
        Assert.True(read.GetProperty("isRead").GetBoolean());

        await owner.DeleteAsync($"/api/notifications/{id}").Is(HttpStatusCode.Forbidden);
        await friend.DeleteAsync($"/api/notifications/{id}").Is(HttpStatusCode.NoContent);

        var hidden = await SaveAsync(TestData.Post(Owner, Visibility.Private));
        await stranger.PostJsonAsync("/api/notifications", new { contentId = hidden.Id, actionMessage = "liked", status = "Public" })
            .Is(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteByContent_RemovesOnlyYourOwn_UnlessYouOwnTheContent()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        var byFriend = await SaveAsync(TestData.PostNotification(post.Id, Friend, Owner));
        var byStranger = await SaveAsync(TestData.PostNotification(post.Id, Stranger, Owner));

        using var friend = As(Friend);
        await friend.DeleteAsync($"/api/notifications?contentId={post.Id}").Is(HttpStatusCode.NoContent);
        await using (var db = Db())
            Assert.Equal([byStranger.Id], await db.Notifications.Where(n => n.PostId == post.Id).Select(n => n.Id).ToListAsync());

        using var owner = As(Owner);
        await owner.DeleteAsync($"/api/notifications?contentId={post.Id}").Is(HttpStatusCode.NoContent);
        await using (var db = Db())
            Assert.False(await db.Notifications.AnyAsync(n => n.PostId == post.Id));
        Assert.NotEqual(byFriend.Id, byStranger.Id);
    }

    [Fact]
    public async Task MessageBadges_AreUpsertedBySenders_AndMarkedReadByTheReceiver()
    {
        using var owner = As(Owner);
        var conversationId = (await (await owner.PostJsonAsync("/api/conversations/direct/messages",
            new { receiverId = Friend.Id, content = new { message = "yo" } })).ReadJsonAsync(HttpStatusCode.OK)).GetProperty("conversationId").GetString();

        using var stranger = As(Stranger);
        await stranger.PutJsonAsync("/api/message-notifications", new { conversationId, receiverId = Friend.Id, message = "spoof" })
            .Is(HttpStatusCode.NotFound);

        var badge = await (await owner.PutJsonAsync("/api/message-notifications", new { conversationId, receiverId = Friend.Id, message = "yo" }))
            .ReadJsonAsync(HttpStatusCode.OK);
        var again = await (await owner.PutJsonAsync("/api/message-notifications", new { conversationId, receiverId = Friend.Id, message = "yo 2" }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(badge.GetProperty("notiId").GetString(), again.GetProperty("notiId").GetString());
        Assert.Equal("yo 2", again.GetProperty("message").GetString());

        var id = badge.GetProperty("notiId").GetString();
        await owner.PatchJsonAsync($"/api/message-notifications/{id}", new { isRead = true }).Is(HttpStatusCode.Forbidden);
        using var friend = As(Friend);
        Assert.True((await (await friend.PatchJsonAsync($"/api/message-notifications/{id}", new { isRead = true }))
            .ReadJsonAsync(HttpStatusCode.OK)).GetProperty("isRead").GetBoolean());
    }

    [Fact]
    public async Task GroupMessageBadges_GoToMembers_AndEachMarksTheirOwn()
    {
        var group = await SaveAsync(TestData.Group(Owner, Friend.Id));
        using var owner = As(Owner);
        var conversationId = (await (await owner.PostJsonAsync($"/api/groups/{group.Id}/messages", new { content = new { message = "hey" } }))
            .ReadJsonAsync(HttpStatusCode.OK)).GetProperty("conversationId").GetString();

        using var stranger = As(Stranger);
        await stranger.PutJsonAsync("/api/group-message-notifications", new { conversationId, groupId = group.Id, members = new[] { Friend.Id } })
            .Is(HttpStatusCode.Forbidden);

        var badge = await (await owner.PutJsonAsync("/api/group-message-notifications",
            new { conversationId, groupId = group.Id, members = new[] { Owner.Id, Friend.Id, Stranger.Id }, message = "hey" }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal([Friend.Id], badge.GetProperty("receiverId").Strings());

        var id = badge.GetProperty("notiId").GetString();
        await owner.PatchJsonAsync($"/api/group-message-notifications/{id}", new { isRead = true }).Is(HttpStatusCode.Forbidden);
        using var friend = As(Friend);
        Assert.True((await (await friend.PatchJsonAsync($"/api/group-message-notifications/{id}", new { isRead = true }))
            .ReadJsonAsync(HttpStatusCode.OK)).GetProperty("isRead").GetBoolean());
    }
}
