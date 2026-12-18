using System.Net;
using System.Text.Json;
using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>
/// Phase 3: every GET route returns what the browser store returned for the seed (filters, order, JSON shape), and
/// only what the caller may see.
/// </summary>
[Collection(PostgresCollection.Name)]
public class ReadTests(PostgresApiFactory factory)
{
    private static readonly string[] SeedUsers = ["seed-alice", "seed-bob", "seed-chai", "seed-admin"];

    private HttpClient As(string userId) => factory.CreateClientFor(userId);

    private async Task<User> NewUserAsync()
    {
        await using var db = factory.CreateDbContext();
        var user = TestData.User();
        await db.SaveAsync(user);
        return user;
    }

    private static string[] SeedIds(JsonElement list, string idProperty) =>
        list.Strings(idProperty).Where(id => id.StartsWith("seed-")).ToArray();

    // ---- users ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Users_FilterByUids_ExcludeAndSortByFirstNameDesc()
    {
        using var alice = As("seed-alice");

        var some = await alice.GetJsonAsync("/api/users?uids=seed-bob,seed-chai&uids=seed-admin&excludeUid=seed-chai&sort=firstName_desc");

        Assert.Equal(["seed-bob", "seed-admin"], some.Strings("uid")); // Bob, Admin
        await alice.GetJsonAsync("/api/users?sort=nonsense", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Users_ShowEmailOnlyToThemselvesAndAdmins_AndSavedPostsOnlyToThemselves()
    {
        await using (var db = factory.CreateDbContext())
        {
            var saver = TestData.User();
            await db.SaveAsync(saver);
            await db.SaveAsync(new SavedPost(saver.Id, "seed-post-2", TestData.Now));
            using var self = As(saver.Id);
            var mine = await self.GetJsonAsync($"/api/users/{saver.Id}");
            Assert.Equal(["seed-post-2"], mine.GetProperty("savedPosts").Strings("postId"));
            Assert.Equal(saver.Email, mine.GetProperty("email").GetString());

            using var other = As("seed-alice");
            var theirs = await other.GetJsonAsync($"/api/users/{saver.Id}");
            Assert.Equal("", theirs.GetProperty("email").GetString());
            Assert.Equal(0, theirs.GetProperty("savedPosts").GetArrayLength());

            using var admin = As("seed-admin");
            Assert.Equal(saver.Email, (await admin.GetJsonAsync($"/api/users/{saver.Id}")).GetProperty("email").GetString());
        }

        using var alice = As("seed-alice");
        var aliceProfile = await alice.GetJsonAsync("/api/users/seed-alice");
        Assert.Equal(["seed-bob", "seed-chai"], aliceProfile.GetProperty("friendList").Strings("friendId").Order());
        await alice.GetJsonAsync("/api/users/no-such-user", HttpStatusCode.NotFound);
    }

    // ---- posts ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Posts_Feed_IsNewestFirst_AndHidesFriendsOnlyPostsFromStrangers()
    {
        using var alice = As("seed-alice");
        Assert.Equal(["seed-post-1", "seed-post-5", "seed-post-2", "seed-post-3", "seed-post-4"],
            SeedIds(await alice.GetJsonAsync("/api/posts"), "id"));

        using var bob = As("seed-bob"); // Alice's friend: sees her Friends-only post
        Assert.Contains("seed-post-4", SeedIds(await bob.GetJsonAsync("/api/posts"), "id"));

        var stranger = await NewUserAsync();
        using var strangerClient = As(stranger.Id);
        var strangerFeed = SeedIds(await strangerClient.GetJsonAsync("/api/posts"), "id");
        Assert.Equal(["seed-post-1", "seed-post-5", "seed-post-2", "seed-post-3"], strangerFeed);
        await strangerClient.GetJsonAsync("/api/posts/seed-post-4", HttpStatusCode.NotFound);

        using var admin = As("seed-admin"); // admins see everything (reports)
        Assert.Contains("seed-post-4", SeedIds(await admin.GetJsonAsync("/api/posts"), "id"));
    }

    [Fact]
    public async Task Posts_Filters_MatchTheBrowserStore()
    {
        using var alice = As("seed-alice");

        Assert.Equal(["seed-post-1", "seed-post-4"], SeedIds(await alice.GetJsonAsync("/api/posts?owner=seed-alice"), "id"));
        Assert.Equal(["seed-post-2", "seed-post-4"], SeedIds(await alice.GetJsonAsync("/api/posts?hashTagTopic=%23study"), "id"));
        Assert.Equal(["seed-post-5"], SeedIds(await alice.GetJsonAsync("/api/posts?groupId=seed-group-1"), "id"));
        Assert.Equal(["seed-post-1"], SeedIds(await alice.GetJsonAsync("/api/posts?participant=seed-alice&owner=seed-alice&hashTagTopic=%23campuslife"), "id"));

        var post3Date = (await alice.GetJsonAsync("/api/posts/seed-post-3")).GetProperty("date").GetString()!;
        var post4Date = (await alice.GetJsonAsync("/api/posts/seed-post-4")).GetProperty("date").GetString()!;
        Assert.Contains("seed-post-3", SeedIds(await alice.GetJsonAsync($"/api/posts?date={post3Date}"), "id"));
        var range = SeedIds(await alice.GetJsonAsync($"/api/posts?dateFrom={post4Date}&dateTo={post3Date}"), "id");
        Assert.Contains("seed-post-3", range);
        Assert.Contains("seed-post-4", range);
        Assert.DoesNotContain("seed-post-1", range);

        var problem = await (await alice.GetAsync("/api/posts?date=yesterday")).ReadProblemAsync(HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty("date", out _));
    }

    [Fact]
    public async Task Post_HasTheFrontendShape()
    {
        using var alice = As("seed-alice");

        var post = await alice.GetJsonAsync("/api/posts/seed-post-1");

        Assert.Equal("seed-alice", post.GetProperty("owner").GetString());
        Assert.Equal("#campuslife", post.GetProperty("hashTagTopic").GetString());
        Assert.Equal("Public", post.GetProperty("status").GetString());
        Assert.Equal(["post_seed_sunset.svg"], post.GetProperty("photoPost").Strings());
        Assert.Equal(["seed-bob"], post.GetProperty("likes").Strings("likeBy"));
        Assert.Equal(["seed-bob", "seed-chai"], post.GetProperty("comments").Strings("author").Order());
        Assert.Equal(["seed-alice"], post.GetProperty("participants").Strings());
        Assert.Matches(@"^\d{1,2}/\d{1,2}/\d{4}$", post.GetProperty("date").GetString());
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", post.GetProperty("dateCreated").GetString());
        Assert.Equal("Angkaew reservoir", post.GetProperty("location").GetString());
        Assert.False(post.TryGetProperty("updateAt", out _));   // optional fields are left out, not null
        Assert.False(post.TryGetProperty("groupId", out _));

        var groupPost = await alice.GetJsonAsync("/api/posts/seed-post-5");
        Assert.Equal("Football Club", groupPost.GetProperty("groupName").GetString());
    }

    [Fact]
    public async Task PrivateGroupPosts_AreVisibleToMembersOnly()
    {
        await using var db = factory.CreateDbContext();
        var (host, member, outsider) = (TestData.User(), TestData.User(), TestData.User());
        var group = Group.Create(TestData.Id("g"), "Secret club", host.Id, GroupPrivacy.Private, "", "", TestData.Now, [member.Id]);
        await db.SaveAsync(host, member, outsider, group);
        var post = TestData.Post(host, Visibility.Public, group.Id);
        await db.SaveAsync(post);

        using var memberClient = As(member.Id);
        Assert.Equal([post.Id], (await memberClient.GetJsonAsync($"/api/posts?groupId={group.Id}")).Strings("id"));

        using var outsiderClient = As(outsider.Id);
        Assert.Equal(0, (await outsiderClient.GetJsonAsync($"/api/posts?groupId={group.Id}")).GetArrayLength());
        await outsiderClient.GetJsonAsync($"/api/posts/{post.Id}", HttpStatusCode.NotFound);
        // The group itself is still listed (with its privacy), as the UI shows private groups with a lock.
        Assert.Equal("Private", (await outsiderClient.GetJsonAsync($"/api/groups/{group.Id}")).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Reports_AreShownToAdmins_AndToEachReporterForTheirOwn()
    {
        await using var db = factory.CreateDbContext();
        var (owner, reporter) = (TestData.User(), TestData.User());
        var post = TestData.Post(owner);
        post.AddReport(TestData.Id("r"), reporter.Id, "spam", TestData.Now);
        await db.SaveAsync(owner, reporter, post);

        using var ownerClient = As(owner.Id);
        Assert.Equal(0, (await ownerClient.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("reportPost").GetArrayLength());
        using var reporterClient = As(reporter.Id);
        var own = (await reporterClient.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("reportPost");
        Assert.Equal([reporter.Id], own.Strings("uid"));
        using var admin = As("seed-admin");
        var all = (await admin.GetJsonAsync($"/api/posts/{post.Id}")).GetProperty("reportPost");
        Assert.Equal("spam", all[0].GetProperty("reason").GetString());
        Assert.Equal(post.Id, all[0].GetProperty("postId").GetString());
    }

    // ---- events ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Events_HaveTheFrontendShape_SortByStartDate_AndHidePrivateOnes()
    {
        using var alice = As("seed-alice");
        var e = await alice.GetJsonAsync("/api/events/seed-event-1");
        Assert.Equal("Open Art Exhibition", e.GetProperty("title").GetString());
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", e.GetProperty("startDate").GetString());
        Assert.Equal("10:00", e.GetProperty("startTime").GetString());
        Assert.Equal("18:00", e.GetProperty("endTime").GetString());
        Assert.Equal(18, e.GetProperty("ageRage").GetInt32());
        Assert.Equal(["seed-alice"], e.GetProperty("interest").Strings("interestBy"));
        Assert.Equal("seed-chai", e.GetProperty("owner").GetString());

        Assert.Contains("seed-event-1", SeedIds(await alice.GetJsonAsync("/api/events?topic=%23art&sort=startDate"), "eventId"));
        Assert.Empty(SeedIds(await alice.GetJsonAsync("/api/events?owner=seed-alice"), "eventId"));
        await alice.GetJsonAsync("/api/events?sort=title", HttpStatusCode.BadRequest);

        await using var db = factory.CreateDbContext();
        var owner = TestData.User();
        var hidden = Event.Create(TestData.Id("e"), owner.Id, new EventDetails("Private party", DateOnly.FromDateTime(TestData.Now),
            new TimeOnly(9, 0), DateOnly.FromDateTime(TestData.Now), new TimeOnly(10, 0), "", "#test", 0, "", Visibility.Private, ""), TestData.Now);
        await db.SaveAsync(owner, hidden);
        await alice.GetJsonAsync($"/api/events/{hidden.Id}", HttpStatusCode.NotFound);
        using var ownerClient = As(owner.Id);
        await ownerClient.GetJsonAsync($"/api/events/{hidden.Id}");
    }

    [Fact]
    public async Task Events_SortByStartDate_PutsTheLatestStartFirst()
    {
        await using var db = factory.CreateDbContext();
        var owner = TestData.User();
        Event At(int days) => Event.Create(TestData.Id("e"), owner.Id, new EventDetails("E", DateOnly.FromDateTime(TestData.Now.AddDays(days)),
            new TimeOnly(9, 0), DateOnly.FromDateTime(TestData.Now.AddDays(days)), new TimeOnly(10, 0), "", "#sort", 0, "", Visibility.Public, ""), TestData.Now);
        var (early, late) = (At(1), At(9));
        await db.SaveAsync(owner, early, late);
        using var client = As(owner.Id);

        var sorted = (await client.GetJsonAsync($"/api/events?owner={owner.Id}&sort=startDate")).Strings("eventId");

        Assert.Equal([late.Id, early.Id], sorted);
    }

    // ---- groups ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Groups_FilterByMemberAndHost_WithTheHostListedFirst()
    {
        using var alice = As("seed-alice");

        var mine = await alice.GetJsonAsync("/api/groups?member=seed-alice");
        var club = mine.EnumerateArray().Single(g => g.GetProperty("gId").GetString() == "seed-group-1");
        Assert.Equal("Football Club", club.GetProperty("groupName").GetString());
        Assert.Equal(["seed-bob", "seed-alice"], club.GetProperty("members").Strings());
        Assert.Contains("seed-group-1", SeedIds(await alice.GetJsonAsync("/api/groups?hostId=seed-bob"), "gId"));
        Assert.Empty(SeedIds(await alice.GetJsonAsync("/api/groups?member=seed-chai"), "gId"));
    }

    // ---- chats -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task DirectConversations_AreReadableByParticipantsOnly()
    {
        using var alice = As("seed-alice");
        var chats = await alice.GetJsonAsync("/api/conversations/direct?participant=seed-alice");
        var chat = chats.EnumerateArray().Single(c => c.GetProperty("conversationId").GetString() == "seed-conv-1");
        Assert.Equal("seed-bob", chat.GetProperty("senderId").GetString());
        Assert.Equal(["Hey Alice! Are you coming to practice?", "Yes, see you there!"], chat.GetProperty("content").Strings("message"));
        Assert.Equal(["seed-alice", "seed-bob"], chat.GetProperty("content").Strings("receiverId"));
        Assert.Equal(["seed-bob", "seed-alice"], chat.GetProperty("participants").Strings());

        using var chai = As("seed-chai");
        await chai.GetJsonAsync("/api/conversations/direct/seed-conv-1", HttpStatusCode.NotFound);
        Assert.DoesNotContain("seed-conv-1",
            (await chai.GetJsonAsync("/api/conversations/direct?participant=seed-alice")).Strings("conversationId"));
    }

    [Fact]
    public async Task GroupConversations_AreReadableByParticipantsAndMembers()
    {
        using var alice = As("seed-alice");
        var chat = await alice.GetJsonAsync("/api/conversations/group/seed-gconv-1");
        Assert.Equal("seed-group-1", chat.GetProperty("receiverId").GetString());
        Assert.Equal(["seed-group-1"], chat.GetProperty("content").Strings("receiverId"));
        Assert.Equal(["seed-gconv-1"], (await alice.GetJsonAsync("/api/groups/seed-group-1/messages")).Strings("conversationId"));
        Assert.Contains("seed-gconv-1", (await alice.GetJsonAsync("/api/conversations/group?participant=seed-alice")).Strings("conversationId"));

        using var chai = As("seed-chai");
        Assert.Equal(0, (await chai.GetJsonAsync("/api/groups/seed-group-1/messages")).GetArrayLength());
        await chai.GetJsonAsync("/api/conversations/group/seed-gconv-1", HttpStatusCode.NotFound);
    }

    // ---- notifications ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Notifications_AreShownToRecipientsAndTheirAuthor_WithPerRecipientReadState()
    {
        using var alice = As("seed-alice");
        var mine = (await alice.GetJsonAsync("/api/notifications?receiverId=seed-alice")).EnumerateArray()
            .Single(n => n.GetProperty("notiId").GetString() == "seed-noti-1");
        Assert.Equal("seed-post-1", mine.GetProperty("contentId").GetString());
        Assert.Equal("seed-bob", mine.GetProperty("actionBy").GetString());
        Assert.StartsWith("liked Sunset", mine.GetProperty("actionMessage").GetString());
        Assert.Equal(["seed-alice"], mine.GetProperty("receiverId").Strings());

        using var bob = As("seed-bob"); // the author finds it by content (to remove it when undoing a like)
        Assert.Contains("seed-noti-1", (await bob.GetJsonAsync("/api/notifications?contentId=seed-post-1")).Strings("notiId"));

        using var chai = As("seed-chai");
        Assert.DoesNotContain("seed-noti-1", (await chai.GetJsonAsync("/api/notifications?contentId=seed-post-1")).Strings("notiId"));
        await chai.GetJsonAsync("/api/notifications/seed-noti-1", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MessageNotifications_AreShownToTheirReceiverAndSenderOnly()
    {
        await using var db = factory.CreateDbContext();
        var (a, b, c) = (TestData.User(), TestData.User(), TestData.User());
        var chat = Conversation.StartDirect(TestData.Id("c"), a.Id, b.Id, TestData.Now);
        await db.SaveAsync(a, b, c, chat);
        var badge = MessageNotification.Create(TestData.Id("mn"), chat.Id, a.Id, b.Id, "hi", TestData.Now);
        var group = TestData.Group(a, b.Id);
        await db.SaveAsync(badge, group);
        var groupChat = Conversation.StartGroup(TestData.Id("gc"), group.Id, [a.Id, b.Id], TestData.Now);
        await db.SaveAsync(groupChat);
        var groupBadge = GroupMessageNotification.Create(TestData.Id("gmn"), groupChat.Id, group.Id, a.Id, [b.Id], "yo", TestData.Now);
        await db.SaveAsync(groupBadge);

        using var receiver = As(b.Id);
        var shown = (await receiver.GetJsonAsync($"/api/message-notifications?receiverId={b.Id}")).EnumerateArray().Single();
        Assert.Equal("hi", shown.GetProperty("message").GetString());
        Assert.False(shown.GetProperty("isRead").GetBoolean());
        var groupShown = (await receiver.GetJsonAsync($"/api/group-message-notifications?groupId={group.Id}")).EnumerateArray().Single();
        Assert.Equal([b.Id], groupShown.GetProperty("receiverId").Strings());

        using var stranger = As(c.Id);
        Assert.Equal(0, (await stranger.GetJsonAsync($"/api/message-notifications?receiverId={b.Id}")).GetArrayLength());
        await stranger.GetJsonAsync($"/api/group-message-notifications/{groupBadge.Id}", HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/users")]
    [InlineData("/api/posts")]
    [InlineData("/api/events")]
    [InlineData("/api/groups")]
    [InlineData("/api/conversations/direct")]
    [InlineData("/api/conversations/group")]
    [InlineData("/api/notifications")]
    [InlineData("/api/message-notifications")]
    [InlineData("/api/group-message-notifications")]
    public async Task EveryRead_NeedsAToken(string url)
    {
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
    }
}
