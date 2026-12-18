using CmuExplore.Application.Events;
using CmuExplore.Application.Posts;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

/// <summary>Events: the same rules as posts.</summary>
[ApiController]
[Route("api/events")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class EventsController(IEventQueries queries, IEventCommands commands) : ControllerBase
{
    /// <summary>Events the caller may see: newest first, or latest start first with <c>sort=startDate</c>.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EventDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<EventDto>> List([FromQuery] EventFilter filter, CancellationToken cancellationToken) =>
        queries.ListAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EventDto> Get(string id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);

    [HttpPost]
    [ProducesResponseType<EventDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EventDto>> Create(CreateEventRequest request, CancellationToken cancellationToken)
    {
        var e = await commands.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = e.EventId }, e);
    }

    /// <summary>Owner only. Editable: title, dates and times, location, topic, ageRage, details, status, coverPhoto.</summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<EventDto> Update(string id, UpdateEventRequest request, CancellationToken cancellationToken) =>
        commands.UpdateAsync(id, request, cancellationToken);

    /// <summary>Owner or admin. Also removes the event's notifications.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await commands.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/interests")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AddInterest(string id, CancellationToken cancellationToken)
    {
        await commands.AddInterestAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes the caller's own interest.</summary>
    [HttpDelete("{id}/interests/{uid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveInterest(string id, string uid, CancellationToken cancellationToken)
    {
        await commands.RemoveInterestAsync(id, uid, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/shares")]
    [ProducesResponseType<ShareUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ShareUserDto>> AddShare(string id, AddShareRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await commands.AddShareAsync(id, request, cancellationToken));

    [HttpDelete("{id}/shares/{shareId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveShare(string id, string shareId, CancellationToken cancellationToken)
    {
        await commands.RemoveShareAsync(id, shareId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/reports")]
    [ProducesResponseType<EventReportDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<EventReportDto>> AddReport(string id, AddReportRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await commands.AddReportAsync(id, request, cancellationToken));

    /// <summary>Admins only.</summary>
    [HttpDelete("{id}/reports/{reportId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveReport(string id, string reportId, CancellationToken cancellationToken)
    {
        await commands.RemoveReportAsync(id, reportId, cancellationToken);
        return NoContent();
    }
}
