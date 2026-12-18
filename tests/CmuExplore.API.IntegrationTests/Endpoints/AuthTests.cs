using System.Net;
using System.Text.Json;
using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Phase 2: Supabase token validation, PUT /api/users/me, the admin policy and the dev token.</summary>
[Collection(PostgresCollection.Name)]
public class AuthTests(PostgresApiFactory factory)
{
    private static string NewUserId() => Guid.NewGuid().ToString(); // Supabase ids are UUIDs

    [Fact]
    public async Task NoToken_Returns401ProblemDetails()
    {
        using var client = factory.CreateClient();

        await (await client.PutAsync("/api/users/me", null)).ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    public static TheoryData<string, string> BadTokens()
    {
        var id = NewUserId();
        return new()
        {
            { "expired", TestTokens.Supabase(id, "a@example.com", expires: DateTime.UtcNow.AddMinutes(-5)) },
            { "wrong audience", TestTokens.Supabase(id, "a@example.com", audience: "anon") },
            { "wrong issuer", TestTokens.Supabase(id, "a@example.com", issuer: "https://other.supabase.co/auth/v1") },
            { "unknown key", TestTokens.Supabase(id, "a@example.com", key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "x" }) },
            { "dev token outside Development", DevToken(id) },
            { "garbage", "not.a.token" },
        };
    }

    [Theory]
    [MemberData(nameof(BadTokens))]
    public async Task InvalidToken_Returns401(string because, string token)
    {
        using var client = PostgresApiFactory.WithToken(factory.CreateClient(), token);

        var response = await client.PutAsync("/api/users/me", null);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, because);
    }

    [Fact]
    public async Task EnsureProfile_CreatesTheProfileFromTheToken_ThenReturnsIt()
    {
        var id = NewUserId();
        var email = $"{Guid.NewGuid():N}@example.com";
        using var client = factory.CreateClientFor(id, email.ToUpperInvariant(),
            new { full_name = "Somchai Jaidee", avatar_url = "https://example.com/a.png" });

        var created = await (await client.PutAsync("/api/users/me", null)).ReadJsonAsync(HttpStatusCode.Created);
        Assert.Equal(id, created.GetProperty("uid").GetString());
        Assert.Equal(email, created.GetProperty("email").GetString());
        Assert.Equal("Somchai", created.GetProperty("firstName").GetString());
        Assert.Equal("Jaidee", created.GetProperty("lastName").GetString());
        Assert.Equal("user", created.GetProperty("userRole").GetString());
        Assert.Equal("None", created.GetProperty("faculty").GetString());
        Assert.Equal("default.png", created.GetProperty("profilePhoto").GetString());
        Assert.True(created.GetProperty("isActive").GetBoolean());
        Assert.Equal(0, created.GetProperty("friendList").GetArrayLength());
        Assert.EndsWith("Z", created.GetProperty("createdAt").GetString());

        var again = await (await client.PutAsync("/api/users/me", null)).ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(created.GetProperty("createdAt").GetString(), again.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task EnsureProfile_UsesBodyNamesOnCreate_AndFallsBackToTheEmailPrefix()
    {
        using var named = factory.CreateClientFor(NewUserId());
        var withNames = await (await named.PutJsonAsync("/api/users/me", new { firstName = "Mali", lastName = "Sook" }))
            .ReadJsonAsync(HttpStatusCode.Created);
        Assert.Equal("Mali", withNames.GetProperty("firstName").GetString());

        var id = NewUserId();
        using var plain = factory.CreateClientFor(id, $"prefix{id[..8]}@example.com");
        var fromEmail = await (await plain.PutAsync("/api/users/me", null)).ReadJsonAsync(HttpStatusCode.Created);
        Assert.Equal($"prefix{id[..8]}", fromEmail.GetProperty("firstName").GetString());
    }

    [Fact]
    public async Task EnsureProfile_WithTheLegacyHs256Secret_Works()
    {
        var id = NewUserId();
        using var client = PostgresApiFactory.WithToken(factory.CreateClient(), TestTokens.Legacy(id, $"{Guid.NewGuid():N}@example.com"));

        var user = await (await client.PutAsync("/api/users/me", null)).ReadJsonAsync(HttpStatusCode.Created);

        Assert.Equal(id, user.GetProperty("uid").GetString());
    }

    [Fact]
    public async Task EnsureProfile_ForAnExistingSeedUser_KeepsTheirProfileAndRole()
    {
        using var client = factory.CreateClientFor("seed-admin", "admin@example.com");

        var admin = await (await client.PutAsync("/api/users/me", null)).ReadJsonAsync(HttpStatusCode.OK);

        Assert.Equal("admin", admin.GetProperty("userRole").GetString());
        Assert.Equal("Admin", admin.GetProperty("firstName").GetString());
    }

    [Fact]
    public async Task EnsureProfile_WithAnEmailUsedByAnotherAccount_Returns409()
    {
        using var client = factory.CreateClientFor(NewUserId(), "alice@example.com");

        await (await client.PutAsync("/api/users/me", null)).ReadProblemAsync(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task EnsureProfile_ForATokenWithoutEmail_Returns401()
    {
        using var client = PostgresApiFactory.WithToken(factory.CreateClient(), TestTokens.Supabase(NewUserId(), email: null));

        await (await client.PutAsync("/api/users/me", null)).ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("seed-admin", HttpStatusCode.OK)]
    [InlineData("seed-alice", HttpStatusCode.Forbidden)]
    [InlineData("no-profile-yet", HttpStatusCode.Forbidden)]
    public async Task AdminPolicy_ChecksTheRoleInTheDatabase(string userId, HttpStatusCode expected)
    {
        using var client = factory.CreateClientFor(userId);

        var response = await client.GetAsync("/api/test-probe/admin");

        Assert.Equal(expected, response.StatusCode);
    }


    [Fact]
    public async Task EnsureProfile_SentSeveralTimesAtOnce_CreatesOneProfile_AndEveryCallSucceeds()
    {
        // At first sign-in the browser sends several PUT /users/me together (one per auth event).
        var userId = TestData.Id("race");
        var clients = Enumerable.Range(0, 24).Select(_ => factory.CreateClientFor(userId, $"{userId}@example.com")).ToList();
        using var start = new SemaphoreSlim(0);

        var requests = clients.Select(async c => { await start.WaitAsync(); return await c.PutAsync("/api/users/me", null); }).ToList();
        start.Release(clients.Count);
        var responses = await Task.WhenAll(requests);

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created, $"got {(int)r.StatusCode}"));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.Users.CountAsync(u => u.Id == userId));
        clients.ForEach(c => c.Dispose());
    }
    [Fact]
    public async Task DevToken_InDevelopment_SignsInASeededAccount()
    {
        using var dev = factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using var client = dev.CreateClient();

        var session = await (await client.PostJsonAsync("/api/dev/token", new { email = "Alice@Example.com" }))
            .ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("seed-alice", session.GetProperty("user").GetProperty("uid").GetString());
        Assert.InRange(session.GetProperty("expiresIn").GetInt32(), 60, 3600);

        PostgresApiFactory.WithToken(client, session.GetProperty("accessToken").GetString()!);
        var me = await (await client.PutAsync("/api/users/me", null)).ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("seed-alice", me.GetProperty("uid").GetString());

        await (await dev.CreateClient().PostJsonAsync("/api/dev/token", new { email = "nobody@example.com" }))
            .ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DevToken_ForANewDemoAccount_UsesItsUid_SoTheProfileCanBeCreated()
    {
        using var dev = factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using var client = dev.CreateClient();
        var uid = TestData.Id("demo");
        var email = $"{uid}@example.com";

        var session = await (await client.PostJsonAsync("/api/dev/token", new { email, uid })).ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(uid, session.GetProperty("user").GetProperty("uid").GetString());
        PostgresApiFactory.WithToken(client, session.GetProperty("accessToken").GetString()!);
        var me = await (await client.PutJsonAsync("/api/users/me", new { firstName = "Demo", lastName = "Person" }))
            .ReadJsonAsync(HttpStatusCode.Created);
        Assert.Equal(uid, me.GetProperty("uid").GetString());

        using var other = dev.CreateClient();
        // A known email keeps its own id, whatever uid is sent.
        var alice = await (await other.PostJsonAsync("/api/dev/token", new { email = "alice@example.com", uid })).ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("seed-alice", alice.GetProperty("user").GetProperty("uid").GetString());
        // An id already taken by another email is refused.
        await (await other.PostJsonAsync("/api/dev/token", new { email = "someone.else@example.com", uid = "seed-bob" }))
            .ReadProblemAsync(HttpStatusCode.Conflict);
        await (await other.PostJsonAsync("/api/dev/token", new { email = "x@example.com", uid = "not valid!" }))
            .ReadProblemAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DevToken_DoesNotExistOutsideDevelopment()
    {
        using var client = factory.CreateClientFor("seed-alice"); // signed in, so a missing route is a 404

        var response = await client.PostJsonAsync("/api/dev/token", new { email = "alice@example.com" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_MarksProtectedOperations_AndLeavesTheDevTokenPublic()
    {
        using var client = factory.WithWebHostBuilder(b => b.UseEnvironment("Development")).CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var paths = document.RootElement.GetProperty("paths");

        Assert.True(paths.GetProperty("/api/users/me").GetProperty("put").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/dev/token").GetProperty("post").TryGetProperty("security", out _));
    }

    /// <summary>A token signed with the dev key, as /api/dev/token would make it.</summary>
    private static string DevToken(string userId) => TestTokens.Supabase(userId, "a@example.com",
        issuer: "cmu-explore-dev",
        key: new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(TestTokens.DevSigningKey)) { KeyId = "dev" },
        algorithm: SecurityAlgorithms.HmacSha256);
}
