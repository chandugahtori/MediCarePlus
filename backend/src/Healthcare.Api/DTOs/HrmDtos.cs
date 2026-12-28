using System.ComponentModel.DataAnnotations;

namespace Healthcare.Api.DTOs;

public class DepartmentAttendanceBarDto
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public int PresentCount { get; set; }
    public int TotalCount { get; set; }
}

public class AttentionItemDto
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string Shift { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public string Severity { get; set; } = "amber"; // amber | red
}

public class HrmDashboardDto
{
    public int PresentToday { get; set; }
    public int TotalActiveStaff { get; set; }
    public int LateArrivalsToday { get; set; }
    public int OnLeaveToday { get; set; }
    public int PendingLeavesCount { get; set; }
    public int AbsentToday { get; set; }
    public string LatestPayrollMonth { get; set; } = string.Empty;
    public string LatestPayrollStatus { get; set; } = "Draft";
    public List<DepartmentAttendanceBarDto> DepartmentAttendance { get; set; } = new();
    public List<AttentionItemDto> NeedsAttention { get; set; } = new();
}

public class DepartmentDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int EmployeeCount { get; set; }
}

public class DepartmentUpsertDto
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}

public class EmployeeDto
{
    public int Id { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public int? UserId { get; set; }
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Designation { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;
    public string Shift { get; set; } = string.Empty;
    public DateTime JoinDate { get; set; }
    public decimal MonthlyGross { get; set; }
    public decimal BasicAmount { get; set; }
    public decimal HraAmount { get; set; }
    public decimal SpecialAmount { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class EmployeeCreateDto
{
    [Required]
    public int DepartmentId { get; set; }

    public int? UserId { get; set; }

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? Phone { get; set; }

    [Required, MaxLength(100)]
    public string Designation { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string EmploymentType { get; set; } = "Full-Time";

    [Required, MaxLength(40)]
    public string Shift { get; set; } = "Day";

    [Required]
    public DateTime JoinDate { get; set; }

    [Range(0, 10_000_000)]
    public decimal MonthlyGross { get; set; } = 35000;

    [MaxLength(20)]
    public string Status { get; set; } = "Active";
}

public class EmployeeUpdateDto
{
    [Required]
    public int DepartmentId { get; set; }

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? Phone { get; set; }

    [Required, MaxLength(100)]
    public string Designation { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string EmploymentType { get; set; } = "Full-Time";

    [Required, MaxLength(40)]
    public string Shift { get; set; } = "Day";

    [Required]
    public DateTime JoinDate { get; set; }

    [Range(0, 10_000_000)]
    public decimal MonthlyGross { get; set; } = 35000;

    [Required, MaxLength(20)]
    public string Status { get; set; } = "Active";
}

public class AttendanceDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public DateTime? CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsLate { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Notes { get; set; }
}

public class AttendanceMatrixRowDto
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string Shift { get; set; } = string.Empty;
    public Dictionary<int, string> Days { get; set; } = new();
    public int PresentCount { get; set; }
    public int LeaveCount { get; set; }
    public int AbsentCount { get; set; }
}

public class AttendanceMatrixDto
{
    public string Month { get; set; } = string.Empty;
    public int DaysInMonth { get; set; }
    public List<AttendanceMatrixRowDto> Rows { get; set; } = new();
}

public class RegularizeAttendanceDto
{
    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public DateTime Date { get; set; }

    [Required, MaxLength(10)]
    public string Status { get; set; } = "P"; // P, H, L, A, WO, HO

    public string? Notes { get; set; }
}

public class ClockActionDto
{
    [MaxLength(300)]
    public string? Notes { get; set; }
}

public class LeaveRequestDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string LeaveType { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNotes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ApplyLeaveDto
{
    [Required, MaxLength(30)]
    public string LeaveType { get; set; } = "Casual";

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class LeaveDecisionDto
{
    [MaxLength(500)]
    public string? ReviewNotes { get; set; }
}

public class SalaryComponentDto
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "Earning"; // Earning | Deduction
    public string Calculation { get; set; } = "Fixed"; // Fixed | PercentOfGross
    public decimal Value { get; set; }
}

public class SalarySettingsDto
{
    public decimal BasicPercent { get; set; } = 50;
    public decimal HraPercent { get; set; } = 20;
    public decimal SpecialPercent { get; set; } = 30;
    public decimal OtStartsAfterHours { get; set; } = 9;
    public decimal OtRateMultiplier { get; set; } = 2;
    public decimal NightAllowance { get; set; } = 300;
    public bool PfEnabled { get; set; } = true;
    public decimal PfRatePercent { get; set; } = 12;
    public decimal PfCapMonthly { get; set; } = 1800;
    public bool EsiEnabled { get; set; } = true;
    public decimal EsiRatePercent { get; set; } = 0.75m;
    public decimal EsiGrossThreshold { get; set; } = 21000;
    public bool PtEnabled { get; set; } = true;
    public decimal PtAmountMonthly { get; set; } = 200;
    public decimal PtEarningsThreshold { get; set; } = 15000;
    public bool TdsEnabled { get; set; } = true;
    public decimal TdsStandardDeduction { get; set; } = 75000;
    public decimal TdsCessPercent { get; set; } = 4;
    public List<SalaryComponentDto> AdditionalComponents { get; set; } = new();
}

public class PayslipDto
{
    public int Id { get; set; }
    public int PayrollRunId { get; set; }
    public string Month { get; set; } = string.Empty;
    public string RunStatus { get; set; } = string.Empty;
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public decimal PaidDays { get; set; }
    public int WorkingDays { get; set; }
    public decimal LopDays { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal BasicAmount { get; set; }
    public decimal HraAmount { get; set; }
    public decimal SpecialAmount { get; set; }
    public decimal OtAmount { get; set; }
    public decimal NightAmount { get; set; }
    public decimal GrossEarnings { get; set; }
    public decimal PfAmount { get; set; }
    public decimal EsiAmount { get; set; }
    public decimal PtAmount { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal LopDeduction { get; set; }
    public decimal TotalDeductions => PfAmount + EsiAmount + PtAmount + TdsAmount;
    public decimal NetPay { get; set; }
    public string? Flag { get; set; }
}

public class PayrollRunDto
{
    public int Id { get; set; }
    public string Month { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";
    public decimal TotalGross { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNet { get; set; }
    public decimal TotalLopAmount { get; set; }
    public decimal TotalLopDays { get; set; }
    public DateTime? ComputedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? DisbursedAt { get; set; }
    public List<PayslipDto> Payslips { get; set; } = new();
}

// ---------- AI Employee Onboarding DTOs ----------

public class EmployeePrefillDto
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? DepartmentName { get; set; }
    public string? Designation { get; set; }
    public string? EmploymentType { get; set; }
    public string? Shift { get; set; }
    public DateTime? JoinDate { get; set; }
    public decimal? MonthlyGross { get; set; }
}

public class AiEmployeeExtractionResultDto
{
    public EmployeePrefillDto Prefill { get; set; } = new();
    public string Source { get; set; } = "Unknown";
    public string? Model { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class AiEmployeeTextRequestDto
{
    [Required, MinLength(10), MaxLength(4000)]
    public string Text { get; set; } = string.Empty;
}
