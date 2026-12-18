using CmuExplore.Application.Files;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CmuExplore.Infrastructure.Persistence.Seed;

/// <summary>
/// The frontend's sample data (<c>src/data/local/seed.ts</c>) with the same ids, so screenshots and the QA checklist
/// still apply: 4 users, 5 posts, 1 event, 1 group, a direct chat, a group chat and 1 notification. Times are relative
/// to when the seed runs, as in the frontend. Runs only on a database with no users. The seed's images are written to
/// file storage every time it runs (when missing), so a fresh storage folder gets them back.
/// </summary>
public sealed class DevelopmentSeeder(ApplicationDbContext db, IFileStorage storage, TimeProvider clock, ILogger<DevelopmentSeeder> logger)
{
    /// <summary>The demo accounts (the frontend's <c>SEED_ACCOUNTS</c>).</summary>
    public static readonly IReadOnlyList<(string Id, string Email)> Accounts =
    [
        ("seed-alice", "alice@example.com"),
        ("seed-bob", "bob@example.com"),
        ("seed-chai", "chai@example.com"),
        ("seed-admin", "admin@example.com"),
    ];

    /// <summary>The frontend stores a post's day in the poster's local time; seed users are in Chiang Mai.</summary>
    private static readonly TimeZoneInfo SeedTimeZone = FindBangkok();

    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        await EnsureSeedImagesAsync(cancellationToken);

        if (await db.Users.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Database already has users; skipping the development seed.");
            return false;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        DateTime Ago(int days, int hours = 0) => now.AddDays(-days).AddHours(-hours);
        DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, SeedTimeZone));
        DateOnly UtcDay(int offsetDays) => DateOnly.FromDateTime(now.AddDays(offsetDays));

        // ---- users --------------------------------------------------------------------------------------
        var alice = NewUser("seed-alice", "Alice", "Chen", "alice@example.com", "Engineering", Ago(30));
        var bob = NewUser("seed-bob", "Bob", "Smith", "bob@example.com", "Science", Ago(30));
        var chai = NewUser("seed-chai", "Chai", "Wong", "chai@example.com", "Fine Arts", Ago(30));
        var admin = NewUser("seed-admin", "Admin", "Demo", "admin@example.com", "Engineering", Ago(30), UserRole.Admin);

        var friendsSince = Ago(20);
        alice.AddFriend(bob.Id, friendsSince);
        alice.AddFriend(chai.Id, friendsSince);
        bob.AddFriend(alice.Id, friendsSince);
        chai.AddFriend(alice.Id, friendsSince);

        // ---- group (before its post) -------------------------------------------------------------------
        var football = Group.Create("seed-group-1", "Football Club", bob.Id, GroupPrivacy.Public,
            "Weekly football games on the main field.", "group_seed_football.svg", Ago(10), [bob.Id, alice.Id]);

        // ---- posts --------------------------------------------------------------------------------------
        Post NewPost(string id, User owner, string caption, string hashtag, DateTime when,
            Visibility status = Visibility.Public, string? groupId = null, string[]? photos = null, string? location = null) =>
            Post.Create(id, owner.Id, caption, hashtag, status, LocalDay(when), when, groupId, photos, "", location);

        var post1 = NewPost("seed-post-1", alice, "Sunset at Ang Kaew reservoir today. Who's joining next week?",
            "#campuslife", Ago(0, 2), photos: ["post_seed_sunset.svg"], location: "Angkaew reservoir");
        post1.AddLike(bob.Id, Ago(0, 1));
        post1.AddComment("seed-c1", bob.Id, "Count me in!", Ago(0, 1));
        post1.AddComment("seed-c2", chai.Id, "Beautiful photo 😍", Ago(0, 1));

        var post2 = NewPost("seed-post-2", bob, "Anyone have notes from the data structures lecture?", "#study", Ago(1));

        var post3 = NewPost("seed-post-3", chai, "Our art exhibition opens on Friday at the art center 🎨", "#art", Ago(2));
        post3.AddLike(alice.Id, Ago(1));
        post3.AddLike(bob.Id, Ago(1));

        var post4 = NewPost("seed-post-4", alice, "Friends-only: study group at my place tonight.", "#study", Ago(3),
            Visibility.Friend);

        var post5 = NewPost("seed-post-5", bob, "Football club practice moved to 5pm.", "#football", Ago(0, 5),
            groupId: football.Id);

        // ---- event --------------------------------------------------------------------------------------
        var exhibition = Event.Create("seed-event-1", chai.Id, new EventDetails(
            Title: "Open Art Exhibition",
            StartDate: UtcDay(3),
            StartTime: new TimeOnly(10, 0),
            EndDate: UtcDay(5),
            EndTime: new TimeOnly(18, 0),
            Location: "Chiang mai university art center",
            Topic: "#art",
            AgeRange: 18,
            Details: "Student works from the Faculty of Fine Arts. Free entry.",
            Status: Visibility.Public,
            CoverPhoto: "event_seed_art.svg"), Ago(2));
        exhibition.AddInterest(alice.Id, Ago(1));

        // ---- chats --------------------------------------------------------------------------------------
        var direct = Conversation.StartDirect("seed-conv-1", bob.Id, alice.Id, Ago(0, 3));
        direct.AddMessage(bob.Id, alice.Id, "Hey Alice! Are you coming to practice?", "", [], Ago(0, 3));
        direct.AddMessage(alice.Id, bob.Id, "Yes, see you there!", "", [], Ago(0, 3));

        var clubChat = Conversation.StartGroup("seed-gconv-1", football.Id, [bob.Id, alice.Id], Ago(5));
        clubChat.AddMessage(bob.Id, null, "Welcome to the club chat ⚽", "", [], Ago(5));

        // ---- notification -------------------------------------------------------------------------------
        var liked = Notification.ForPost("seed-noti-1", post1.Id, new NotificationDetails(
            ActionMessage: $"liked {post1.Caption}",
            ActionById: bob.Id,
            ActionTo: null,
            Status: "Public",
            RecipientIds: [alice.Id]), Ago(0, 1));

        db.Users.AddRange(alice, bob, chai, admin);
        db.Groups.Add(football);
        db.Posts.AddRange(post1, post2, post3, post4, post5);
        db.Events.Add(exhibition);
        db.Conversations.AddRange(direct, clubChat);
        db.Notifications.Add(liked);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Loaded the development seed: 4 users, 5 posts, 1 event, 1 group, 2 chats, 1 notification.");
        return true;
    }

    private static User NewUser(string id, string firstName, string lastName, string email, string faculty,
        DateTime createdAt, UserRole role = UserRole.User)
    {
        var user = User.Create(id, email, firstName, lastName, createdAt, role);
        user.UpdateProfile(firstName.ToLowerInvariant(), firstName, lastName, faculty, "3", $"Hi, I'm {firstName}!", "");
        user.SetPhotos($"{id}_avatar.svg", "seed_cover.svg");
        return user;
    }

    /// <summary>Writes any missing seed image and its <c>files</c> row (uploaded by nobody, so only admins can replace them).</summary>
    private async Task EnsureSeedImagesAsync(CancellationToken cancellationToken)
    {
        var known = await db.Files.Select(f => f.Name).ToListAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var (name, svg) in SeedImages.All)
        {
            var bytes = SeedImages.Bytes(svg);
            try
            {
                if (!await storage.ExistsAsync(name, cancellationToken))
                    await storage.WriteAsync(name, new MemoryStream(bytes), SeedImages.ContentType, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // e.g. a Supabase bucket that accepts only raster images refuses the SVG samples. The rest of the seed
                // still loads; those avatars and covers just don't show.
                logger.LogWarning(ex, "Could not store the sample image {Name}; skipping it.", name);
                continue;
            }
            if (!known.Contains(name))
                db.Files.Add(StoredFile.Create(name, SeedImages.ContentType, bytes.Length, uploadedById: null, now));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static TimeZoneInfo FindBangkok()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("UTC+07", TimeSpan.FromHours(7), "UTC+07", "UTC+07");
        }
    }
}
