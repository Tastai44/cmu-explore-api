using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Enums;
using CmuExplore.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CmuExplore.API.IntegrationTests.Persistence;

/// <summary>The development seed matches the frontend's <c>seed.ts</c>, ids included.</summary>
[Collection(PostgresCollection.Name)]
public class SeedTests(PostgresApiFactory factory)
{
    [Fact]
    public async Task Seed_LoadsTheFrontendSampleData_WithTheSameIds()
    {
        await using var db = factory.CreateDbContext();

        var users = await db.Users.Include(u => u.Friendships).Where(u => u.Id.StartsWith("seed-")).ToListAsync();
        Assert.Equal(["seed-admin", "seed-alice", "seed-bob", "seed-chai"], users.Select(u => u.Id).Order());
        Assert.Equal(UserRole.Admin, users.Single(u => u.Id == "seed-admin").Role);
        Assert.Equal(["seed-bob", "seed-chai"], users.Single(u => u.Id == "seed-alice").Friendships.Select(f => f.FriendId).Order());
        Assert.Equal(["seed-alice"], users.Single(u => u.Id == "seed-bob").Friendships.Select(f => f.FriendId));
        Assert.Equal("seed-alice_avatar.svg", users.Single(u => u.Id == "seed-alice").ProfilePhoto);

        var posts = await db.Posts.Include(p => p.Likes).Include(p => p.Comments)
            .Where(p => p.Id.StartsWith("seed-")).ToListAsync();
        Assert.Equal(["seed-post-1", "seed-post-2", "seed-post-3", "seed-post-4", "seed-post-5"], posts.Select(p => p.Id).Order());
        var post1 = posts.Single(p => p.Id == "seed-post-1");
        Assert.Equal(["seed-bob"], post1.Likes.Select(l => l.UserId));
        Assert.Equal(["seed-c1", "seed-c2"], post1.Comments.Select(c => c.Id).Order());
        Assert.Equal(["post_seed_sunset.svg"], post1.Photos);
        Assert.Equal(Visibility.Friend, posts.Single(p => p.Id == "seed-post-4").Status);
        Assert.Equal("seed-group-1", posts.Single(p => p.Id == "seed-post-5").GroupId);
        Assert.Equal(2, posts.Single(p => p.Id == "seed-post-3").Likes.Count);

        var seedEvent = await db.Events.Include(e => e.Interests).SingleAsync(e => e.Id == "seed-event-1");
        Assert.Equal(18, seedEvent.AgeRange);
        Assert.Equal(["seed-alice"], seedEvent.Interests.Select(i => i.UserId));

        var group = await db.Groups.Include(g => g.Members).SingleAsync(g => g.Id == "seed-group-1");
        Assert.Equal("seed-bob", group.HostId);
        Assert.Equal(["seed-alice", "seed-bob"], group.Members.Select(m => m.UserId).Order());

        var direct = await db.Conversations.Include(c => c.Messages).SingleAsync(c => c.Id == "seed-conv-1");
        Assert.Equal(ConversationKind.Direct, direct.Kind);
        Assert.Equal(["Hey Alice! Are you coming to practice?", "Yes, see you there!"],
            direct.Messages.OrderBy(m => m.Id).Select(m => m.Text));
        var clubChat = await db.Conversations.Include(c => c.Messages).SingleAsync(c => c.Id == "seed-gconv-1");
        Assert.Equal("seed-group-1", clubChat.GroupId);
        Assert.Single(clubChat.Messages);

        var notification = await db.Notifications.Include(n => n.Recipients).SingleAsync(n => n.Id == "seed-noti-1");
        Assert.Equal("seed-post-1", notification.PostId);
        Assert.Equal(["seed-alice"], notification.Recipients.Select(r => r.UserId));
    }

    [Fact]
    public async Task Seed_DoesNothingWhenTheDatabaseAlreadyHasUsers()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        var seeded = await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync();

        Assert.False(seeded);
    }
}
