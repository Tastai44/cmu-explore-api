using System.Net;
using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Phase 4: post writes and the BACKEND_PLAN.md §8 rules for posts, comments, shares and reports.</summary>
[Collection(PostgresCollection.Name)]
public class PostWriteTests(PostgresApiFactory factory) : WriteTestBase(factory)
{
    [Fact]
    public async Task Create_OwnsThePostAsTheCaller_KeepsAClientId_AndRefusesATakenOne()
    {
        using var owner = As(Owner);
        var id = TestData.Id("p");

        var post = await (await owner.PostJsonAsync("/api/posts", new
        {
            id, caption = "Hello", hashTagTopic = "#new", status = "Public", photoPost = new[] { "a.png" },
            owner = Stranger.Id, likes = new[] { new { likeBy = Stranger.Id } }, date = "12/18/2026",
        })).ReadJsonAsync(HttpStatusCode.Created);

        Assert.Equal(id, post.GetProperty("id").GetString());
        Assert.Equal(Owner.Id, post.GetProperty("owner").GetString());
        Assert.Equal(0, post.GetProperty("likes").GetArrayLength());
        Assert.Equal("12/18/2026", post.GetProperty("date").GetString());
        Assert.Equal([Owner.Id], post.GetProperty("participants").Strings());
        await owner.PostJsonAsync("/api/posts", new { id, status = "Public" }).Is(HttpStatusCode.Conflict);
        await owner.PostJsonAsync("/api/posts", new { status = "Everyone" }).Is(HttpStatusCode.BadRequest);
        await owner.PostJsonAsync("/api/posts", new { id = "not an id!", status = "Public" }).Is(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Create_InAGroup_IsForMembersOnly()
    {
        var group = await SaveAsync(TestData.Group(Owner));
        using var stranger = As(Stranger);
        await stranger.PostJsonAsync("/api/posts", new { status = "Public", groupId = group.Id }).Is(HttpStatusCode.Forbidden);

        using var owner = As(Owner);
        await owner.PostJsonAsync("/api/posts", new { status = "Public", groupId = group.Id }).Is(HttpStatusCode.Created);
        await owner.PostJsonAsync("/api/posts", new { status = "Public", groupId = "no-such-group" }).Is(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_IsForTheOwnerOnly_AndChangesOnlyEditableFields()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        await friend.PatchJsonAsync($"/api/posts/{post.Id}", new { caption = "hacked" }).Is(HttpStatusCode.Forbidden);

        using var owner = As(Owner);
        var updated = await (await owner.PatchJsonAsync($"/api/posts/{post.Id}", new
        {
            caption = "edited", status = "Friend", owner = Stranger.Id, likes = new[] { new { likeBy = Stranger.Id } },
        })).ReadJsonAsync(HttpStatusCode.OK);

        Assert.Equal("edited", updated.GetProperty("caption").GetString());
        Assert.Equal("Friend", updated.GetProperty("status").GetString());
        Assert.Equal("#test", updated.GetProperty("hashTagTopic").GetString()); // not sent: kept
        Assert.Equal(Owner.Id, updated.GetProperty("owner").GetString());
        Assert.Equal(0, updated.GetProperty("likes").GetArrayLength());
        Assert.True(updated.TryGetProperty("updateAt", out _));
    }

    [Fact]
    public async Task WritesToAPostTheCallerCantSee_Are404()
    {
        var post = await SaveAsync(TestData.Post(Owner, Visibility.Friend));
        using var stranger = As(Stranger);

        await stranger.PatchJsonAsync($"/api/posts/{post.Id}", new { caption = "x" }).Is(HttpStatusCode.NotFound);
        await stranger.DeleteAsync($"/api/posts/{post.Id}").Is(HttpStatusCode.NotFound);
        await stranger.PostAsync($"/api/posts/{post.Id}/likes", null).Is(HttpStatusCode.NotFound);
        await stranger.PostJsonAsync($"/api/posts/{post.Id}/comments", new { text = "hi" }).Is(HttpStatusCode.NotFound);
        await stranger.PutAsync($"/api/users/{Stranger.Id}/saved-posts/{post.Id}", null).Is(HttpStatusCode.NotFound);

        using var friend = As(Friend);
        await friend.PostAsync($"/api/posts/{post.Id}/likes", null).Is(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_IsForTheOwnerOrAnAdmin_AndCascades()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        var other = await SaveAsync(TestData.Post(Owner));
        await SaveAsync(TestData.PostNotification(post.Id, Friend, Owner));
        await SaveAsync(new SavedPost(Friend.Id, post.Id, TestData.Now));

        using var friend = As(Friend);
        await friend.DeleteAsync($"/api/posts/{post.Id}").Is(HttpStatusCode.Forbidden);

        using var owner = As(Owner);
        await owner.DeleteAsync($"/api/posts/{post.Id}").Is(HttpStatusCode.NoContent);
        await owner.GetJsonAsync($"/api/posts/{post.Id}", HttpStatusCode.NotFound);
        await using (var db = Db())
        {
            Assert.False(await db.Notifications.AnyAsync(n => n.PostId == post.Id));
            Assert.False(await db.Users.Where(u => u.Id == Friend.Id).SelectMany(u => u.SavedPosts).AnyAsync());
        }

        using var admin = As(Admin);
        await admin.DeleteAsync($"/api/posts/{other.Id}").Is(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Likes_AreTheCallers_AndOnlyYourOwnCanBeRemoved()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        await friend.PostJsonAsync($"/api/posts/{post.Id}/likes", new { likeBy = Stranger.Id }).Is(HttpStatusCode.NoContent);
        await friend.PostAsync($"/api/posts/{post.Id}/likes", null).Is(HttpStatusCode.NoContent); // a repeat is a no-op

        using var owner = As(Owner);
        Assert.Equal([Friend.Id], (await owner.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("likes").Strings("likeBy"));
        await owner.DeleteAsync($"/api/posts/{post.Id}/likes/{Friend.Id}").Is(HttpStatusCode.Forbidden);
        await friend.DeleteAsync($"/api/posts/{post.Id}/likes/{Friend.Id}").Is(HttpStatusCode.NoContent);
        Assert.Equal(0, (await owner.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("likes").GetArrayLength());
    }

    [Fact]
    public async Task Comments_OnlyTheAuthorEditsOrDeletes_AndDeletingRemovesItsNotification()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        var comment = await (await friend.PostJsonAsync($"/api/posts/{post.Id}/comments", new { text = "nice", author = Stranger.Id }))
            .ReadJsonAsync(HttpStatusCode.Created);
        var commentId = comment.GetProperty("id").GetString()!;
        Assert.Equal(Friend.Id, comment.GetProperty("author").GetString());
        var noti = await (await friend.PostJsonAsync("/api/notifications", new
        {
            contentId = post.Id, actionMessage = "commented on your post", receiverId = new[] { Owner.Id }, status = "Public",
        })).ReadJsonAsync(HttpStatusCode.Created);

        using var owner = As(Owner); // even the post's owner can't touch someone else's comment
        await owner.PatchJsonAsync($"/api/posts/{post.Id}/comments/{commentId}", new { text = "x" }).Is(HttpStatusCode.Forbidden);
        await owner.DeleteAsync($"/api/posts/{post.Id}/comments/{commentId}").Is(HttpStatusCode.Forbidden);
        await owner.PutJsonAsync($"/api/posts/{post.Id}/comments", Array.Empty<object>()).Is(HttpStatusCode.Forbidden);
        await owner.PutJsonAsync($"/api/posts/{post.Id}/comments", new[] { new { id = commentId, text = "changed" } })
            .Is(HttpStatusCode.Forbidden);

        var edited = await (await friend.PutJsonAsync($"/api/posts/{post.Id}/comments", new[] { new { id = commentId, text = "very nice" } }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("very nice", edited[0].GetProperty("text").GetString());
        await friend.PutJsonAsync($"/api/posts/{post.Id}/comments", new[] { new { id = "new-one", text = "sneaky" } })
            .Is(HttpStatusCode.BadRequest);

        await friend.DeleteAsync($"/api/posts/{post.Id}/comments/{commentId}").Is(HttpStatusCode.NoContent);
        Assert.Equal(0, (await owner.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("comments").GetArrayLength());
        await owner.GetJsonAsync($"/api/notifications/{noti.GetProperty("notiId").GetString()}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SetComments_DeletingYourOwnCommentByLeavingItOut_Works()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        using var owner = As(Owner);
        var mine = (await (await friend.PostJsonAsync($"/api/posts/{post.Id}/comments", new { text = "mine" }))
            .ReadJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString();
        var theirs = (await (await owner.PostJsonAsync($"/api/posts/{post.Id}/comments", new { text = "theirs" }))
            .ReadJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString();

        var left = await (await friend.PutJsonAsync($"/api/posts/{post.Id}/comments", new[] { new { id = theirs, text = "theirs" } }))
            .ReadJsonAsync(HttpStatusCode.OK);

        Assert.Equal([theirs!], left.Strings("id"));
        Assert.DoesNotContain(mine!, left.Strings("id"));
    }

    [Fact]
    public async Task Shares_GoOnlyToYourselfFriendsOrGroups_AndTheSharerOrOwnerRemovesThem()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        await friend.PostJsonAsync($"/api/posts/{post.Id}/shares", new { shareTo = Stranger.Id, status = "Friend", participantUid = Stranger.Id })
            .Is(HttpStatusCode.Forbidden);
        await friend.PostJsonAsync($"/api/posts/{post.Id}/shares", new { shareTo = "", status = "Everyone" }).Is(HttpStatusCode.BadRequest);

        var share = await (await friend.PostJsonAsync($"/api/posts/{post.Id}/shares",
            new { shareTo = Owner.Id, status = "Friend", participantUid = Owner.Id, shareBy = Stranger.Id })).ReadJsonAsync(HttpStatusCode.Created);
        Assert.Equal(Friend.Id, share.GetProperty("shareBy").GetString());
        var shareId = share.GetProperty("id").GetString();
        var noti = await (await friend.PostJsonAsync("/api/notifications", new
        {
            contentId = post.Id, actionMessage = "shared your post", receiverId = new[] { Owner.Id }, status = "Friend",
        })).ReadJsonAsync(HttpStatusCode.Created);

        using var stranger = As(Stranger);
        await stranger.DeleteAsync($"/api/posts/{post.Id}/shares/{shareId}").Is(HttpStatusCode.Forbidden);
        await friend.DeleteAsync($"/api/posts/{post.Id}/shares/{shareId}").Is(HttpStatusCode.NoContent);

        using var owner = As(Owner);
        Assert.Equal(0, (await owner.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("shareUsers").GetArrayLength());
        await owner.GetJsonAsync($"/api/notifications/{noti.GetProperty("notiId").GetString()}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reports_AreFiledByTheCaller_AndOnlyAdminsRemoveThem()
    {
        var post = await SaveAsync(TestData.Post(Owner));
        using var friend = As(Friend);
        var report = await (await friend.PostJsonAsync($"/api/posts/{post.Id}/reports", new { reason = "spam", uid = Stranger.Id }))
            .ReadJsonAsync(HttpStatusCode.Created);
        Assert.Equal(Friend.Id, report.GetProperty("uid").GetString());
        var reportId = report.GetProperty("id").GetString();

        using var owner = As(Owner);
        await owner.DeleteAsync($"/api/posts/{post.Id}/reports/{reportId}").Is(HttpStatusCode.Forbidden);
        using var admin = As(Admin);
        await admin.DeleteAsync($"/api/posts/{post.Id}/reports/{reportId}").Is(HttpStatusCode.NoContent);
        await admin.DeleteAsync($"/api/posts/{post.Id}/reports/{reportId}").Is(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ACallerWithoutAProfile_CantCreateContent()
    {
        using var nobody = Factory.CreateClientFor(TestData.Id("ghost"));

        await nobody.PostJsonAsync("/api/posts", new { status = "Public" }).Is(HttpStatusCode.Forbidden);
    }
}
