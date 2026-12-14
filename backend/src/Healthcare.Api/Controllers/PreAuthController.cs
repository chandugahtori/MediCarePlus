using Healthcare.Api.DTOs;
using Healthcare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthcare.Api.Controllers;

[ApiController]
[Route("api/preauth")]
[Authorize]
public class PreAuthController : ControllerBase
{
    private readonly IPreAuthService _preAuths;

    public PreAuthController(IPreAuthService preAuths) => _preAuths = preAuths;

    /// <summary>Paged pre-auth list; filter by status or patient (all roles). "mine" scope via ?mine=true (Patient role).</summary>
    [HttpGet]
    [HttpGet("mine")]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? status = null,
        [FromQuery] int? patientId = null,
        [FromQuery] string? search = null,
        [FromQuery] bool mine = false)
    {
        if (mine || Request.Path.Value?.EndsWith("/mine", StringComparison.OrdinalIgnoreCase) == true)
        {
            var email = GetEmail();
            patientId = await _preAuths.FindPatientIdByEmailAsync(email);
        }
        status = status is null ? null : (status.Equals("Submitted", StringComparison.OrdinalIgnoreCase) ? "Pending" : status);
        return Ok(await _preAuths.ListAsync(new PreAuthQuery(page, pageSize, status, patientId, search)));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id) => Ok(await _preAuths.GetByIdAsync(id));

    /// <summary>Initiate a draft pre-authorization (FrontDesk or Admin).</summary>
    [HttpPost]
    [Authorize(Roles = "FrontDesk,Admin")]
    [ProducesResponseType(typeof(PreAuthResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateDraft([FromBody] PreAuthCreateDto dto)
    {
        var created = await _preAuths.CreateDraftAsync(dto, User.Identity?.Name ?? GetEmail());
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Submit a draft to the insurer — status Pending (FrontDesk or Admin).</summary>
    [HttpPost("{id:int}/submit")]
    [HttpPut("{id:int}/submit")]
    [Authorize(Roles = "FrontDesk,Admin")]
    public async Task<IActionResult> Submit(int id)
    {
        return Ok(await _preAuths.SubmitAsync(id, GetEmail()));
    }

    /// <summary>Approve a pending pre-authorization (Admin only).</summary>
    [HttpPost("{id:int}/approve")]
    [HttpPut("{id:int}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Approve(int id, [FromBody] PreAuthDecisionDto? decision)
    {
        return Ok(await _preAuths.ApproveAsync(id, GetEmail(), decision));
    }

    /// <summary>Reject a pending pre-authorization; reason required (Admin only).</summary>
    [HttpPost("{id:int}/reject")]
    [HttpPut("{id:int}/reject")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reject(int id, [FromBody] PreAuthDecisionDto decision)
    {
        return Ok(await _preAuths.RejectAsync(id, GetEmail(), decision));
    }

    private string GetEmail() =>
        User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
        ?? User.FindFirst("email")?.Value
        ?? "unknown";
}
