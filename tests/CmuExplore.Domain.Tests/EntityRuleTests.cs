using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Domain.Tests;

public class EntityRuleTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 5, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("seed-alice", true)]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e", true)] // Supabase user id
    [InlineData("a1b2c3d4e5f6a7b8c9d0", true)]                 // frontend newId()
    [InlineData("", false)]
    [InlineData("has space", false)]
    [InlineData("../etc", false)]
    public void EntityId_AcceptsOnlyWellFormedIds(string id, bool valid) => Assert.Equal(valid, EntityId.IsValid(id));

    [Fact]
    public void EntityId_New_LooksLikeTheFrontendsNewId()
    {
        var id = EntityId.New();
        Assert.Equal(20, id.Length);
        Assert.True(EntityId.IsValid(id));
    }

    [Fact]
    public void User_Create_LowerCasesEmail_AndRejectsInvalidOnes()
    {
        Assert.Equal("alice@example.com", User.Create("u1", " Alice@Example.com ", "A", "C", Now).Email);
        Assert.Throws<DomainException>(() => User.Create("u1", "not-an-email", "A", "C", Now));
    }

    [Fact]
    public void User_CannotBefriendThemselves_AndFriendingTwiceIsANoOp()
    {
        var user = User.Create("u1", "a@example.com", "A", "C", Now);

        Assert.Throws<DomainException>(() => user.AddFriend("u1", Now));
        Assert.True(user.AddFriend("u2", Now));
        Assert.False(user.AddFriend("u2", Now));
        Assert.Single(user.Friendships);
    }

    [Fact]
    public void Post_Create_MakesTheOwnerAParticipant_AndLikesAreOnePerUser()
    {
        var post = Post.Create("p1", "owner", "Hi", "#tag", Visibility.Public, new DateOnly(2026, 12, 18), Now);

        Assert.Equal(["owner"], post.Participants.Select(p => p.ParticipantId));
        Assert.True(post.AddLike("u2", Now));
        Assert.False(post.AddLike("u2", Now));
        Assert.Single(post.Likes);
    }

    [Fact]
    public void Post_AddShare_AddsTheParticipantOnce()
    {
        var post = Post.Create("p1", "owner", "Hi", "#tag", Visibility.Public, new DateOnly(2026, 12, 18), Now);

        post.AddShare("s1", "owner", "u2", "Friend", "u2", Now);
        post.AddShare("s2", "owner", "u2", "Friend", "u2", Now);

        Assert.Equal(2, post.Shares.Count);
        Assert.Equal(["owner", "u2"], post.Participants.Select(p => p.ParticipantId));
    }

    [Fact]
    public void Group_HostIsAlwaysAMember()
    {
        var group = Group.Create("g1", "Club", "host", GroupPrivacy.Public, "", "", Now, ["u2"]);
        Assert.True(group.IsMember("host"));

        Assert.False(group.RemoveMember("host"));
        Assert.True(group.IsMember("host"));

        group.SetMembers(["u3"]);
        Assert.Equal(["host", "u3"], group.Members.Select(m => m.UserId).Order());

        Assert.True(group.RemoveMember("u3"));
        Assert.Equal(["host"], group.Members.Select(m => m.UserId));
    }

    [Fact]
    public void Conversation_AddMessage_MovesUpdatedAtToTheLatestMessage()
    {
        var chat = Conversation.StartDirect("c1", "a", "b", Now);

        chat.AddMessage("b", "a", "hi", "", [], Now.AddMinutes(5));

        Assert.Equal(Now.AddMinutes(5), chat.UpdatedAtUtc);
        Assert.Throws<DomainException>(() => Conversation.StartDirect("c2", "a", "a", Now));
    }

    [Fact]
    public void Notification_NeverNotifiesTheActor_AndReadStateIsPerRecipient()
    {
        var notification = Notification.ForPost("n1", "p1",
            new NotificationDetails("liked", "actor", null, "Public", ["actor", "u1", "u2"]), Now);

        Assert.Equal(["u1", "u2"], notification.Recipients.Select(r => r.UserId));
        Assert.True(notification.MarkRead("u1"));
        Assert.False(notification.MarkRead("stranger"));
        Assert.Equal([true, false], notification.Recipients.Select(r => r.IsRead));
        Assert.Equal("p1", notification.ContentId);
    }

    [Fact]
    public void GroupMessageNotification_Refresh_ReplacesRecipients_AndMarksAllUnread()
    {
        var notification = GroupMessageNotification.Create("n1", "c1", "g1", "sender", ["u1", "u2"], "hi", Now);
        notification.MarkRead("u1");

        notification.Refresh(["u1", "u3"], "again", Now.AddMinutes(1));

        Assert.Equal(["u1", "u3"], notification.Recipients.Select(r => r.UserId).Order());
        Assert.All(notification.Recipients, r => Assert.False(r.IsRead));
        Assert.Equal("again", notification.Message);
    }
}
