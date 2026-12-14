using Healthcare.Api.DTOs;
using Healthcare.Api.Models.Entities;
using Healthcare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthcare.Api.Controllers;

[ApiController]
[Route("api/patients")]
[Authorize] // all patient endpoints require a valid token; reads are broad, writes restricted below
public class PatientsController : ControllerBase
{
    private readonly IPatientService _patients;

    public PatientsController(IPatientService patients) => _patients = patients;

    /// <summary>Paged, searchable patient list (all roles).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PatientResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] string? city = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool descending = false)
    {
        var result = await _patients.SearchAsync(new PatientQuery(page, pageSize, search, status, city, sortBy, descending));
        return Ok(result);
    }

    /// <summary>Single patient by id (all roles).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PatientResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id) => Ok(await _patients.GetByIdAsync(id));

    /// <summary>Look up a patient by MRN (all roles).</summary>
    [HttpGet("mrn/{mrn}")]
    public async Task<IActionResult> GetByMrn(string mrn)
    {
        var result = await _patients.SearchAsync(new PatientQuery(1, 1, Search: mrn));
        var patient = result.Items.FirstOrDefault(p => p.MRN.Equals(mrn, StringComparison.OrdinalIgnoreCase))
            ?? throw new Healthcare.Api.Exceptions.NotFoundException($"No patient with MRN '{mrn}'.");
        return Ok(patient);
    }

    /// <summary>Register a new patient (FrontDesk or Admin).</summary>
    [HttpPost]
    [Authorize(Roles = "FrontDesk,Admin")]
    [ProducesResponseType(typeof(PatientResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] PatientCreateDto dto)
    {
        var registeredBy = GetUserId();
        var created = await _patients.CreateAsync(dto, registeredBy);
        return CreatedAtAction(nameof(GetById), new { id = created.PatientId }, created);
    }

    /// <summary>Update a patient (FrontDesk or Admin).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "FrontDesk,Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] PatientUpdateDto dto)
    {
        return Ok(await _patients.UpdateAsync(id, dto));
    }

    /// <summary>Soft-deactivate or remove a patient (Admin only).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        await _patients.DeleteAsync(id);
        return NoContent();
    }

    private int GetUserId()
    {
        var claim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id
            : throw new Healthcare.Api.Exceptions.UnauthorizedException("Invalid token subject.");
    }
}
