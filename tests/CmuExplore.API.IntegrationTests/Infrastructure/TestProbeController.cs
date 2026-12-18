using CmuExplore.API.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.IntegrationTests.Infrastructure;

/// <summary>Test-only endpoints (added to the API by <see cref="PostgresApiFactory"/>) for checking policies.</summary>
[ApiController]
[Route("api/test-probe")]
public sealed class TestProbeController : ControllerBase
{
    [HttpGet("admin")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    public IActionResult Admin() => Ok();
}
