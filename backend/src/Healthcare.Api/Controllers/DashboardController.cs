using Healthcare.Api.DTOs;
using Healthcare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthcare.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize] // staff dashboard; all authenticated roles may read
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard) => _dashboard = dashboard;

    /// <summary>Front-desk KPIs: totals, today/week registrations, pre-auth pipeline, gender split, recent, 7-day trend.</summary>
    [HttpGet("stats")]
    [ProducesResponseType(typeof(DashboardStatsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Stats() => Ok(await _dashboard.GetStatsAsync());

    /// <summary>Alias consumed by the React app (api/dashboard/frontdesk).</summary>
    [HttpGet("frontdesk")]
    [ProducesResponseType(typeof(DashboardStatsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> FrontDesk() => Ok(await _dashboard.GetStatsAsync());
}
