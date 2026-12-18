using CmuExplore.Application.Chats;
using CmuExplore.Application.Groups;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

/// <summary>Groups and their chat. Only the host edits the group, manages members and deletes it.</summary>
[ApiController]
[Route("api/groups")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class GroupsController(IGroupQueries queries, IGroupCommands commands, IChatQueries chats, IChatCommands chatCommands)
    : ControllerBase
{
    /// <summary>Groups, newest first. <c>member</c>: groups that user belongs to.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GroupDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GroupDto>> List([FromQuery] GroupFilter filter, CancellationToken cancellationToken) =>
        queries.ListAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupDto> Get(string id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);

    /// <summary>Creates a group hosted by the caller.</summary>
    [HttpPost]
    [ProducesResponseType<GroupDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupDto>> Create(CreateGroupRequest request, CancellationToken cancellationToken)
    {
        var group = await commands.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = group.GId }, group);
    }

    /// <summary>Host only. Editable: groupName, status, details, coverPhoto, members (the host always stays).</summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<GroupDto> Update(string id, UpdateGroupRequest request, CancellationToken cancellationToken) =>
        commands.UpdateAsync(id, request, cancellationToken);

    /// <summary>Host only. Also removes the group's posts (and their notifications) and its chat.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await commands.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/members")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddMembers(string id, AddMembersRequest request, CancellationToken cancellationToken)
    {
        await commands.AddMembersAsync(id, request, cancellationToken);
        return NoContent();
    }

    /// <summary>The host removes a member, or a member leaves. Removing the host is a no-op.</summary>
    [HttpDelete("{id}/members/{uid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveMember(string id, string uid, CancellationToken cancellationToken)
    {
        await commands.RemoveMemberAsync(id, uid, cancellationToken);
        return NoContent();
    }

    /// <summary>The group's chat as a list (empty until someone writes, or if the caller can't read it).</summary>
    [HttpGet("{id}/messages")]
    [ProducesResponseType<IReadOnlyList<GroupConversationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GroupConversationDto>> Messages(string id, CancellationToken cancellationToken) =>
        chats.ListGroupAsync(new GroupConversationFilter { GroupId = id }, cancellationToken);

    /// <summary>Members only. Starts the group chat on the first message. Resolves the conversation id.</summary>
    [HttpPost("{id}/messages")]
    [ProducesResponseType<SentMessageResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<SentMessageResult> SendMessage(string id, SendGroupMessageRequest request, CancellationToken cancellationToken) =>
        chatCommands.SendGroupAsync(id, request, cancellationToken);

    /// <summary>Host only: adds people to the group chat.</summary>
    [HttpPost("{id}/messages/participants")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddChatParticipants(string id, AddChatParticipantsRequest request, CancellationToken cancellationToken)
    {
        await chatCommands.AddGroupParticipantsAsync(id, request, cancellationToken);
        return NoContent();
    }
}
