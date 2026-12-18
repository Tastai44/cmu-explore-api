using CmuExplore.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CmuExplore.API.Realtime;

/// <summary>
/// <c>/api/hubs/changes</c>: signed-in clients receive <c>changed(tables)</c> after every write, with the frontend's
/// table names (<c>posts</c>, <c>messages</c> …), and re-fetch what they show. Browsers pass the token as
/// <c>?access_token=</c> (WebSockets can't send headers).
/// </summary>
[Authorize]
public sealed class ChangesHub : Hub
{
    public const string Path = "/api/hubs/changes";
    public const string ChangedMethod = "changed";
}

public sealed class SignalRChangePublisher(IHubContext<ChangesHub> hub) : IChangePublisher
{
    public Task PublishAsync(IReadOnlyCollection<string> tables, CancellationToken cancellationToken) =>
        hub.Clients.All.SendAsync(ChangesHub.ChangedMethod, tables.Order(StringComparer.Ordinal).ToArray(), cancellationToken);
}
