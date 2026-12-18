using CmuExplore.Application.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

[ApiController]
[Route("api/notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class NotificationsController(INotificationQueries queries) : ControllerBase
{
    /// <summary>Notifications sent to the caller or caused by them, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<NotificationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<NotificationDto>> List([FromQuery] NotificationFilter filter, CancellationToken cancellationToken) =>
        queries.ListAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<NotificationDto> Get(string id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}

[ApiController]
[Route("api/message-notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class MessageNotificationsController(INotificationQueries queries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<MessageNotificationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<MessageNotificationDto>> List([FromQuery] MessageNotificationFilter filter,
        CancellationToken cancellationToken) => queries.ListMessageAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<MessageNotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<MessageNotificationDto> Get(string id, CancellationToken cancellationToken) =>
        queries.GetMessageAsync(id, cancellationToken);
}

[ApiController]
[Route("api/group-message-notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class GroupMessageNotificationsController(INotificationQueries queries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GroupMessageNotificationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GroupMessageNotificationDto>> List([FromQuery] GroupMessageNotificationFilter filter,
        CancellationToken cancellationToken) => queries.ListGroupMessageAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<GroupMessageNotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupMessageNotificationDto> Get(string id, CancellationToken cancellationToken) =>
        queries.GetGroupMessageAsync(id, cancellationToken);
}
