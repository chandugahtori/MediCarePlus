using System.Text;
using Healthcare.Api.DTOs;
using Healthcare.Api.Exceptions;
using Healthcare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthcare.Api.Controllers;

[ApiController]
[Route("api/hrm")]
[Authorize]
public class HrmController : ControllerBase
{
    private readonly IHrmService _hrm;

    public HrmController(IHrmService hrm) => _hrm = hrm;

    // ---------- Dashboard ----------

    [HttpGet("dashboard")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Dashboard() => Ok(await _hrm.GetDashboardAsync());

    // ---------- Departments ----------

    [HttpGet("departments")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> GetDepartments() => Ok(await _hrm.GetDepartmentsAsync());

    [HttpPost("departments")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateDepartment([FromBody] DepartmentUpsertDto dto)
    {
        var created = await _hrm.CreateDepartmentAsync(dto);
        return CreatedAtAction(nameof(GetDepartments), new { id = created.Id }, created);
    }

    [HttpPut("departments/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateDepartment(int id, [FromBody] DepartmentUpsertDto dto)
        => Ok(await _hrm.UpdateDepartmentAsync(id, dto));

    [HttpDelete("departments/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteDepartment(int id)
    {
        await _hrm.DeleteDepartmentAsync(id);
        return NoContent();
    }

    // ---------- Employees & AI Onboarding ----------

    [HttpGet("employees")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetEmployees(
        [FromQuery] string? search = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
        => Ok(await _hrm.GetEmployeesAsync(search, departmentId, status, page, pageSize));

    [HttpGet("employees/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetEmployeeById(int id) => Ok(await _hrm.GetEmployeeByIdAsync(id));

    [HttpPost("employees")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateEmployee([FromBody] EmployeeCreateDto dto)
    {
        var created = await _hrm.CreateEmployeeAsync(dto);
        return CreatedAtAction(nameof(GetEmployeeById), new { id = created.Id }, created);
    }

    [HttpPut("employees/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateEmployee(int id, [FromBody] EmployeeUpdateDto dto)
        => Ok(await _hrm.UpdateEmployeeAsync(id, dto));

    [HttpDelete("employees/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteEmployee(int id)
    {
        await _hrm.DeleteEmployeeAsync(id);
        return NoContent();
    }

    [HttpPost("employees/ai-extract-text")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ExtractEmployeeFromText([FromBody] AiEmployeeTextRequestDto dto)
        => Ok(await _hrm.ExtractEmployeeFromTextAsync(dto.Text));

    [HttpPost("employees/ai-extract-image")]
    [Authorize(Roles = "Admin")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> ExtractEmployeeFromImage(IFormFile image)
    {
        if (image is null || image.Length == 0)
            return BadRequest(new { error = "Upload an image file in the 'image' form field." });
        await using var stream = image.OpenReadStream();
        return Ok(await _hrm.ExtractEmployeeFromImageAsync(stream, image.FileName, image.ContentType));
    }

    // ---------- Attendance Matrix & Regularization ----------

    [HttpGet("attendance/matrix")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAttendanceMatrix(
        [FromQuery] string? month = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] string? search = null)
        => Ok(await _hrm.GetAttendanceMatrixAsync(month ?? DateTime.Today.ToString("yyyy-MM"), departmentId, search));

    [HttpPut("attendance/regularize")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RegularizeAttendance([FromBody] RegularizeAttendanceDto dto)
        => Ok(await _hrm.RegularizeAttendanceAsync(dto, GetEmail()));

    [HttpGet("attendance/template")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DownloadAttendanceTemplate([FromQuery] string? month = null)
    {
        var m = month ?? DateTime.Today.ToString("yyyy-MM");
        var csv = await _hrm.GetAttendanceCsvTemplateAsync(m);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"attendance-template-{m}.csv");
    }

    [HttpPost("attendance/import")]
    [Authorize(Roles = "Admin")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportAttendance(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Upload a CSV file." });
        await using var stream = file.OpenReadStream();
        var updated = await _hrm.ImportAttendanceCsvAsync(stream, GetEmail());
        return Ok(new { updated });
    }

    // ---------- Leave Requests (Admin) ----------

    [HttpGet("leaves")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetLeaves([FromQuery] string? status = null, [FromQuery] int? employeeId = null)
        => Ok(await _hrm.GetLeavesAsync(status, employeeId));

    [HttpPut("leaves/{id:int}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ApproveLeave(int id, [FromBody] LeaveDecisionDto? dto = null)
        => Ok(await _hrm.DecideLeaveAsync(id, approve: true, GetEmail(), dto));

    [HttpPut("leaves/{id:int}/reject")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RejectLeave(int id, [FromBody] LeaveDecisionDto? dto = null)
        => Ok(await _hrm.DecideLeaveAsync(id, approve: false, GetEmail(), dto));

    // ---------- Salary Setup & Payroll ----------

    [HttpGet("salary-setup")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetSalarySettings() => Ok(await _hrm.GetSalarySettingsAsync());

    [HttpPut("salary-setup")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateSalarySettings([FromBody] SalarySettingsDto dto)
        => Ok(await _hrm.UpdateSalarySettingsAsync(dto));

    [HttpPost("salary-setup/reset")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ResetSalarySettings() => Ok(await _hrm.ResetSalarySettingsAsync());

    [HttpGet("payroll")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetPayroll([FromQuery] string? month = null)
        => Ok(await _hrm.GetPayrollAsync(month ?? DateTime.Today.AddMonths(-1).ToString("yyyy-MM")));

    [HttpPost("payroll/compute")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ComputePayroll([FromQuery] string? month = null)
        => Ok(await _hrm.ComputePayrollAsync(month ?? DateTime.Today.AddMonths(-1).ToString("yyyy-MM")));

    [HttpPut("payroll/{id:int}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ApprovePayroll(int id)
        => Ok(await _hrm.ApprovePayrollAsync(id, GetEmail()));

    [HttpPut("payroll/{id:int}/disburse")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DisbursePayroll(int id)
        => Ok(await _hrm.DisbursePayrollAsync(id));

    [HttpGet("payroll/{id:int}/export-csv")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ExportPayrollCsv(int id)
    {
        var csv = await _hrm.ExportPayrollBankCsvAsync(id);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"payroll-bank-{id}.csv");
    }

    // ---------- Staff Self-Service (Admin, FrontDesk, Doctor) ----------

    [HttpGet("me")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> MyProfile()
        => Ok(await _hrm.GetMyProfileAsync(GetUserId(), GetEmail()));

    [HttpGet("me/attendance")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> MyAttendance()
        => Ok(await _hrm.GetMyAttendanceAsync(GetUserId(), GetEmail()));

    [HttpPost("me/check-in")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> CheckIn([FromBody] ClockActionDto? dto = null)
        => Ok(await _hrm.CheckInAsync(GetUserId(), GetEmail(), dto));

    [HttpPost("me/check-out")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> CheckOut([FromBody] ClockActionDto? dto = null)
        => Ok(await _hrm.CheckOutAsync(GetUserId(), GetEmail(), dto));

    [HttpGet("me/leaves")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> MyLeaves()
        => Ok(await _hrm.GetMyLeavesAsync(GetUserId(), GetEmail()));

    [HttpPost("me/leaves")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> ApplyLeave([FromBody] ApplyLeaveDto dto)
        => Ok(await _hrm.ApplyLeaveAsync(GetUserId(), GetEmail(), dto));

    [HttpPut("me/leaves/{id:int}/cancel")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> CancelMyLeave(int id)
        => Ok(await _hrm.CancelMyLeaveAsync(GetUserId(), GetEmail(), id));

    [HttpGet("me/payslips")]
    [Authorize(Roles = "Admin,FrontDesk,Doctor")]
    public async Task<IActionResult> MyPayslips()
        => Ok(await _hrm.GetMyPayslipsAsync(GetUserId(), GetEmail()));

    private int GetUserId()
    {
        var claim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : throw new UnauthorizedException("Invalid token subject.");
    }

    private string GetEmail() =>
        User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
        ?? User.FindFirst("email")?.Value
        ?? "unknown";
}
