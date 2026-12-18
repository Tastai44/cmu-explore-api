using CmuExplore.Application.Chats;
using CmuExplore.Application.Groups;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

[ApiController]
[Route("api/groups")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class GroupsController(IGroupQueries queries, IChatQueries chats) : ControllerBase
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

    /// <summary>The group's chat as a list (empty until someone writes, or if the caller can't read it).</summary>
    [HttpGet("{id}/messages")]
    [ProducesResponseType<IReadOnlyList<GroupConversationDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GroupConversationDto>> Messages(string id, CancellationToken cancellationToken) =>
        chats.ListGroupAsync(new GroupConversationFilter { GroupId = id }, cancellationToken);
}
