using CmuExplore.Application.Chats;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

/// <summary>Chats the caller takes part in: direct (the frontend's <c>messages</c>) and group (<c>groupMessages</c>).</summary>
[ApiController]
[Route("api/conversations")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ConversationsController(IChatQueries queries, IChatCommands commands) : ControllerBase
{
    [HttpGet("direct")]
    [ProducesResponseType<IReadOnlyList<DirectConversationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<DirectConversationDto>> ListDirect([FromQuery] DirectConversationFilter filter,
        CancellationToken cancellationToken) => queries.ListDirectAsync(filter, cancellationToken);

    [HttpGet("direct/{id}")]
    [ProducesResponseType<DirectConversationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DirectConversationDto> GetDirect(string id, CancellationToken cancellationToken) =>
        queries.GetDirectAsync(id, cancellationToken);

    /// <summary>Sends a message from the caller to <c>receiverId</c>, starting their conversation if needed.</summary>
    [HttpPost("direct/messages")]
    [ProducesResponseType<SentMessageResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SentMessageResult> SendDirect(SendDirectMessageRequest request, CancellationToken cancellationToken) =>
        commands.SendDirectAsync(request, cancellationToken);

    [HttpGet("group")]
    [ProducesResponseType<IReadOnlyList<GroupConversationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GroupConversationDto>> ListGroup([FromQuery] GroupConversationFilter filter,
        CancellationToken cancellationToken) => queries.ListGroupAsync(filter, cancellationToken);

    [HttpGet("group/{id}")]
    [ProducesResponseType<GroupConversationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupConversationDto> GetGroup(string id, CancellationToken cancellationToken) =>
        queries.GetGroupAsync(id, cancellationToken);
}
