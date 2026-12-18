using System.Net;
using System.Threading.Channels;
using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Phase 7 (server side): writes publish <c>changed(tables)</c> on <c>/api/hubs/changes</c>.</summary>
[Collection(PostgresCollection.Name)]
public class LiveUpdateTests(PostgresApiFactory factory) : WriteTestBase(factory)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private async Task<(HubConnection Connection, ChannelReader<string[]> Changes)> ConnectAsync(string userId)
    {
        var changes = Channel.CreateUnbounded<string[]>();
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Factory.Server.BaseAddress, "api/hubs/changes"), options =>
            {
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(TestTokens.Supabase(userId, $"{userId}@example.com"));
            })
            .Build();
        connection.On<string[]>("changed", tables => changes.Writer.TryWrite(tables));
        await connection.StartAsync();
        return (connection, changes.Reader);
    }

    /// <summary>Waits for a <c>changed</c> message containing every table in <paramref name="expected"/>.</summary>
    private static async Task<string[]> ReceiveAsync(ChannelReader<string[]> changes, params string[] expected)
    {
        using var timeout = new CancellationTokenSource(Wait);
        while (true)
        {
            var tables = await changes.ReadAsync(timeout.Token);
            if (expected.All(tables.Contains))
                return tables;
        }
    }

    [Fact]
    public async Task CreatingAPost_TellsConnectedClientsThatPostsChanged()
    {
        var (connection, changes) = await ConnectAsync(Friend.Id);
        await using var _ = connection;
        using var owner = As(Owner);

        await owner.PostJsonAsync("/api/posts", new { caption = "live", status = "Public" }).Is(HttpStatusCode.Created);

        var tables = await ReceiveAsync(changes, "posts");
        Assert.DoesNotContain("events", tables);
    }

    [Fact]
    public async Task DeletingAGroup_AlsoReportsTheTablesItsCascadesReach()
    {
        var group = await SaveAsync(TestData.Group(Owner, Friend.Id));
        var (connection, changes) = await ConnectAsync(Friend.Id);
        await using var _ = connection;
        using var owner = As(Owner);

        await owner.DeleteAsync($"/api/groups/{group.Id}").Is(HttpStatusCode.NoContent);

        await ReceiveAsync(changes, "groups", "posts", "groupMessages", "groupMessageNotifications");
    }

    [Fact]
    public async Task Messages_AreReportedAsDirectOrGroupChats()
    {
        var (connection, changes) = await ConnectAsync(Friend.Id);
        await using var _ = connection;
        using var owner = As(Owner);

        await owner.PostJsonAsync("/api/conversations/direct/messages", new { receiverId = Friend.Id, content = new { message = "hi" } })
            .Is(HttpStatusCode.OK);

        var tables = await ReceiveAsync(changes, "messages");
        Assert.DoesNotContain("groupMessages", tables);
    }

    [Fact]
    public async Task TheHub_NeedsAToken_WhichBrowsersSendInTheQueryString()
    {
        using var anonymous = Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsync("/api/hubs/changes/negotiate?negotiateVersion=1", null)).StatusCode);

        var token = TestTokens.Supabase(Owner.Id, Owner.Email);
        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsync($"/api/hubs/changes/negotiate?negotiateVersion=1&access_token={token}", null)).StatusCode);
        // Only the hub reads the query string: elsewhere a token there is ignored.
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/posts?access_token={token}")).StatusCode);
    }
}
