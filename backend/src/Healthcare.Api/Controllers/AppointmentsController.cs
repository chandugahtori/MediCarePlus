using Healthcare.Api.Data;
using Healthcare.Api.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Controllers;

/// <summary>
/// Appointment read endpoints consumed by the Doctor and Patient dashboards.
/// Writes (booking) are out of scope for the FrontDesk assignment phase.
/// </summary>
[ApiController]
[Route("api/appointments")]
[Authorize]
public class AppointmentsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AppointmentsController(AppDbContext db) => _db = db;

    private static string StatusName(AppointmentStatus s) => s switch
    {
        AppointmentStatus.Scheduled => "Scheduled",
        AppointmentStatus.Completed => "Completed",
        AppointmentStatus.Cancelled => "Cancelled",
        AppointmentStatus.NoShow => "NoShow",
        _ => s.ToString()
    };

    /// <summary>All appointments, newest first (Doctor/Admin/FrontDesk dashboards).</summary>
    [HttpGet]
    public async Task<IActionResult> All(
        [FromQuery] DateTime? date = null,
        [FromQuery] int? doctorId = null,
        [FromQuery] int? patientId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
            ?? User.FindFirst("email")?.Value;
        var role = User.FindFirst("role")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

        // A Patient only ever sees their own appointments.
        if (role == "Patient" && !string.IsNullOrEmpty(email))
            patientId ??= await _db.Patients.Where(p => p.Email == email)
                .Select(p => (int?)p.PatientId).FirstOrDefaultAsync();

        var query = _db.Appointments.AsNoTracking()
            .Include(a => a.Patient)
            .Include(a => a.Doctor)
            .AsQueryable();

        if (date is not null) query = query.Where(a => a.Date == date.Value.Date);
        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (patientId is not null) query = query.Where(a => a.PatientId == patientId);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(a => a.Date).ThenBy(a => a.TimeSlot)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                id = a.Id,
                patientId = a.PatientId,
                patientName = a.Patient.FirstName + " " + a.Patient.LastName,
                mrn = a.Patient.MRN,
                doctorId = a.DoctorId,
                doctorName = a.Doctor.FullName,
                date = a.Date,
                timeSlot = a.TimeSlot,
                status = StatusName(a.Status),
                reason = a.Reason
            })
            .ToListAsync();

        return Ok(new { items, total, page, pageSize });
    }

    /// <summary>The signed-in patient's (or a doctor's) own appointments.</summary>
    [HttpGet("mine")]
    public async Task<IActionResult> Mine([FromQuery] DateTime? date = null)
    {
        var email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
            ?? User.FindFirst("email")?.Value;
        if (string.IsNullOrEmpty(email)) return Ok(new { items = Array.Empty<object>(), total = 0 });

        var role = User.FindFirst("role")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

        if (role == "Patient")
        {
            var patientId = await _db.Patients.Where(p => p.Email == email)
                .Select(p => (int?)p.PatientId).FirstOrDefaultAsync();
            if (patientId is null) return Ok(new { items = Array.Empty<object>(), total = 0 });

            var rows = await _db.Appointments.AsNoTracking()
                .Where(a => a.PatientId == patientId)
                .OrderByDescending(a => a.Date)
                .Select(a => new
                {
                    a.Id, a.PatientId, a.Date, a.TimeSlot,
                    status = StatusName(a.Status), a.Reason,
                    doctorName = a.Doctor.FullName
                })
                .ToListAsync();
            return Ok(new { items = rows, total = rows.Count });
        }

        // Doctor/other: appointments where they are the doctor.
        var userId = User.FindFirst("sub")?.Value;
        var docQuery = _db.Appointments.AsNoTracking()
            .Include(a => a.Patient);
        var doctorId = await _db.Users.Where(u => u.Email == email).Select(u => (int?)u.Id).FirstOrDefaultAsync();
        if (doctorId is null) return Ok(new { items = Array.Empty<object>(), total = 0 });

        var mine = await _db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId)
            .OrderByDescending(a => a.Date)
            .Select(a => new
            {
                a.Id, a.PatientId, a.Date, a.TimeSlot,
                status = StatusName(a.Status), a.Reason,
                patientName = a.Patient.FirstName + " " + a.Patient.LastName,
                mrn = a.Patient.MRN
            })
            .ToListAsync();
        return Ok(new { items = mine, total = mine.Count });
    }

    /// <summary>Book a new appointment (FrontDesk/Admin/Doctor).</summary>
    [HttpPost]
    [Authorize(Roles = "FrontDesk,Admin,Doctor")]
    public async Task<IActionResult> Create([FromBody] AppointmentCreateRequest body)
    {
        if (!await _db.Patients.AnyAsync(p => p.PatientId == body.PatientId))
            return NotFound(new { message = $"Patient {body.PatientId} not found." });
        if (!await _db.Users.AnyAsync(u => u.Id == body.DoctorId && u.Role == "Doctor"))
            return NotFound(new { message = $"Doctor {body.DoctorId} not found." });

        var appointment = new Appointment
        {
            PatientId = body.PatientId,
            DoctorId = body.DoctorId,
            Date = body.Date.Date,
            TimeSlot = body.TimeSlot,
            Status = AppointmentStatus.Scheduled,
            Reason = body.Reason,
            CreatedAt = DateTime.UtcNow
        };
        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync();
        return Ok(new { id = appointment.Id, status = "Scheduled", appointment.Date, appointment.TimeSlot });
    }

    public record AppointmentCreateRequest(int PatientId, int DoctorId, DateTime Date, string TimeSlot, string? Reason);
}
