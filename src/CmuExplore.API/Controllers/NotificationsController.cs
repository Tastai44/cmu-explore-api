using CmuExplore.Application.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

/// <summary>Activity notifications. <c>actionBy</c> is always the caller; you mark only your own as read.</summary>
[ApiController]
[Route("api/notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class NotificationsController(INotificationQueries queries, INotificationCommands commands) : ControllerBase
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

    /// <summary>Notifies people about the caller's action on a post or event the caller can see.</summary>
    [HttpPost]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationDto>> Create(CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        var notification = await commands.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = notification.NotiId }, notification);
    }

    /// <summary>Recipients only: <c>{ isRead }</c> for the caller. Other fields are ignored.</summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<NotificationDto> MarkRead(string id, MarkReadRequest request, CancellationToken cancellationToken) =>
        commands.MarkReadAsync(id, request, cancellationToken);

    /// <summary>The person who acted, or an admin.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await commands.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// <c>?contentId=</c>: the content's owner or an admin removes all its notifications; anyone else only their own.
    /// </summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeleteByContent([FromQuery] string? contentId, CancellationToken cancellationToken)
    {
        await commands.DeleteByContentAsync(Application.Common.Access.Inputs.Required(contentId, "contentId"), cancellationToken);
        return NoContent();
    }
}

/// <summary>Unread-message badges for direct chats: one per sender → receiver pair.</summary>
[ApiController]
[Route("api/message-notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class MessageNotificationsController(INotificationQueries queries, INotificationCommands commands) : ControllerBase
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

    /// <summary>Creates or refreshes (unread again) the caller's badge for the receiver.</summary>
    [HttpPut]
    [ProducesResponseType<MessageNotificationDto>(StatusCodes.Status200OK)]
    public Task<MessageNotificationDto> Upsert(UpsertMessageNotificationRequest request, CancellationToken cancellationToken) =>
        commands.UpsertMessageAsync(request, cancellationToken);

    /// <summary>The receiver only: <c>{ isRead }</c>.</summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<MessageNotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<MessageNotificationDto> MarkRead(string id, MarkReadRequest request, CancellationToken cancellationToken) =>
        commands.MarkMessageReadAsync(id, request, cancellationToken);
}

/// <summary>Unread-message badges for group chats: one per sender → group pair, read state per member.</summary>
[ApiController]
[Route("api/group-message-notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class GroupMessageNotificationsController(INotificationQueries queries, INotificationCommands commands) : ControllerBase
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

    [HttpPut]
    [ProducesResponseType<GroupMessageNotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<GroupMessageNotificationDto> Upsert(UpsertGroupMessageNotificationRequest request, CancellationToken cancellationToken) =>
        commands.UpsertGroupMessageAsync(request, cancellationToken);

    /// <summary>A recipient marks it read for themselves.</summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<GroupMessageNotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<GroupMessageNotificationDto> MarkRead(string id, MarkReadRequest request, CancellationToken cancellationToken) =>
        commands.MarkGroupMessageReadAsync(id, request, cancellationToken);
}
