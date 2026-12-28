using Healthcare.Api.DTOs;

namespace Healthcare.Api.Services;

public interface IHrmService
{
    Task<HrmDashboardDto> GetDashboardAsync();

    // Departments
    Task<List<DepartmentDto>> GetDepartmentsAsync();
    Task<DepartmentDto> CreateDepartmentAsync(DepartmentUpsertDto dto);
    Task<DepartmentDto> UpdateDepartmentAsync(int id, DepartmentUpsertDto dto);
    Task DeleteDepartmentAsync(int id);

    // Employees
    Task<PagedResult<EmployeeDto>> GetEmployeesAsync(string? search, int? departmentId, string? status, int page, int pageSize);
    Task<EmployeeDto> GetEmployeeByIdAsync(int id);
    Task<EmployeeDto> CreateEmployeeAsync(EmployeeCreateDto dto);
    Task<EmployeeDto> UpdateEmployeeAsync(int id, EmployeeUpdateDto dto);
    Task DeleteEmployeeAsync(int id);

    // AI Employee Onboarding
    Task<AiEmployeeExtractionResultDto> ExtractEmployeeFromTextAsync(string text);
    Task<AiEmployeeExtractionResultDto> ExtractEmployeeFromImageAsync(Stream image, string fileName, string contentType);

    // Attendance Matrix & Regularization
    Task<AttendanceMatrixDto> GetAttendanceMatrixAsync(string month, int? departmentId, string? search);
    Task<AttendanceDto> RegularizeAttendanceAsync(RegularizeAttendanceDto dto, string markedBy);
    Task<string> GetAttendanceCsvTemplateAsync(string month);
    Task<int> ImportAttendanceCsvAsync(Stream csvStream, string markedBy);

    // Leaves (auto-writes L or A to Attendance on Approve)
    Task<List<LeaveRequestDto>> GetLeavesAsync(string? status, int? employeeId);
    Task<LeaveRequestDto> DecideLeaveAsync(int id, bool approve, string reviewedBy, LeaveDecisionDto? dto);

    // Salary Setup & Payroll
    Task<SalarySettingsDto> GetSalarySettingsAsync();
    Task<SalarySettingsDto> UpdateSalarySettingsAsync(SalarySettingsDto dto);
    Task<SalarySettingsDto> ResetSalarySettingsAsync();

    Task<PayrollRunDto> GetPayrollAsync(string month);
    Task<PayrollRunDto> ComputePayrollAsync(string month);
    Task<PayrollRunDto> ApprovePayrollAsync(int id, string approvedBy);
    Task<PayrollRunDto> DisbursePayrollAsync(int id);
    Task<string> ExportPayrollBankCsvAsync(int id);

    // Staff Self-Service
    Task<EmployeeDto> GetMyProfileAsync(int userId, string email);
    Task<List<AttendanceDto>> GetMyAttendanceAsync(int userId, string email);
    Task<AttendanceDto> CheckInAsync(int userId, string email, ClockActionDto? dto);
    Task<AttendanceDto> CheckOutAsync(int userId, string email, ClockActionDto? dto);
    Task<List<LeaveRequestDto>> GetMyLeavesAsync(int userId, string email);
    Task<LeaveRequestDto> ApplyLeaveAsync(int userId, string email, ApplyLeaveDto dto);
    Task<LeaveRequestDto> CancelMyLeaveAsync(int userId, string email, int leaveId);
    Task<List<PayslipDto>> GetMyPayslipsAsync(int userId, string email);
}
