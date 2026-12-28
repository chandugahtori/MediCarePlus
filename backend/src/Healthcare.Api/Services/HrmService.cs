using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Healthcare.Api.Data;
using Healthcare.Api.DTOs;
using Healthcare.Api.Exceptions;

namespace Healthcare.Api.Services;

/// <summary>
/// Smart Hospital HRMS powered by Dapper ORM (Dashboard, Monthly Attendance Matrix,
/// Leave->Attendance sync, Salary Setup, Payroll Engine, Staff Self-Service, and AI Onboarding).
/// </summary>
public class HrmService : IHrmService
{
    private static readonly HashSet<string> ValidEmployeeStatuses = new(StringComparer.OrdinalIgnoreCase) { "Active", "OnLeave", "Inactive" };
    private static readonly HashSet<string> ValidAttendanceCodes = new(StringComparer.OrdinalIgnoreCase) { "P", "H", "L", "A", "WO", "HO" };
    private static readonly HashSet<string> ValidLeaveTypes = new(StringComparer.OrdinalIgnoreCase) { "Casual", "Sick", "Earned", "Unpaid", "Emergency" };

    private readonly IDbConnectionFactory _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<HrmService> _logger;

    public HrmService(
        IDbConnectionFactory db,
        IHttpClientFactory httpClientFactory,
        IConfiguration config,
        ILogger<HrmService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    // ---------------- Dashboard ----------------

    public async Task<HrmDashboardDto> GetDashboardAsync()
    {
        using var conn = _db.CreateConnection();
        var today = DateTime.Today;

        const string sql = @"
SELECT COUNT(*) FROM dbo.Employees WHERE [Status] = N'Active';
SELECT COUNT(*) FROM dbo.Attendance WHERE [Date] = @Today AND [Status] IN (N'P', N'H');
SELECT COUNT(*) FROM dbo.Attendance WHERE [Date] = @Today AND IsLate = 1;
SELECT COUNT(*) FROM dbo.Attendance WHERE [Date] = @Today AND [Status] = N'L';
SELECT COUNT(*) FROM dbo.LeaveRequests WHERE [Status] = N'Pending';
SELECT COUNT(*) FROM dbo.Attendance WHERE [Date] = @Today AND [Status] = N'A';

SELECT TOP 1 [Month], [Status] FROM dbo.PayrollRuns ORDER BY [Month] DESC;

SELECT d.Id AS DepartmentId, d.[Name] AS DepartmentName,
       SUM(CASE WHEN a.[Status] IN (N'P', N'H') THEN 1 ELSE 0 END) AS PresentCount,
       COUNT(e.Id) AS TotalCount
FROM dbo.Departments d
LEFT JOIN dbo.Employees e ON e.DepartmentId = d.Id AND e.[Status] = N'Active'
LEFT JOIN dbo.Attendance a ON a.EmployeeId = e.Id AND a.[Date] = @Today
WHERE d.IsActive = 1
GROUP BY d.Id, d.[Name]
HAVING COUNT(e.Id) > 0
ORDER BY d.Id;

SELECT e.Id AS EmployeeId, e.EmployeeCode, e.FullName AS EmployeeName,
       d.[Name] AS DepartmentName, e.Shift,
       a.[Status], a.IsLate, a.CheckIn
FROM dbo.Attendance a
INNER JOIN dbo.Employees e ON e.Id = a.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE a.[Date] = @Today AND (a.[Status] = N'A' OR a.IsLate = 1)
ORDER BY CASE WHEN a.[Status] = N'A' THEN 0 ELSE 1 END, e.FullName;";

        using var multi = await conn.QueryMultipleAsync(sql, new { Today = today });
        var totalActive = await multi.ReadSingleAsync<int>();
        var present = await multi.ReadSingleAsync<int>();
        var late = await multi.ReadSingleAsync<int>();
        var onLeave = await multi.ReadSingleAsync<int>();
        var pendingLeaves = await multi.ReadSingleAsync<int>();
        var absent = await multi.ReadSingleAsync<int>();

        var payrollRow = await multi.ReadFirstOrDefaultAsync<(string Month, string Status)?>();
        var deptBars = (await multi.ReadAsync<DepartmentAttendanceBarDto>()).ToList();
        var rawAttention = (await multi.ReadAsync<(int EmployeeId, string EmployeeCode, string EmployeeName, string DepartmentName, string Shift, string Status, bool IsLate, DateTime? CheckIn)>()).ToList();

        var attention = rawAttention.Select(r => new AttentionItemDto
        {
            EmployeeId = r.EmployeeId,
            EmployeeCode = r.EmployeeCode,
            EmployeeName = r.EmployeeName,
            DepartmentName = r.DepartmentName,
            Shift = r.Shift,
            StatusLabel = r.Status == "A"
                ? "Absent"
                : (r.CheckIn.HasValue ? $"Late {r.CheckIn.Value:HH:mm}" : "Late"),
            Severity = r.Status == "A" ? "red" : "amber"
        }).ToList();

        var defaultMonth = today.AddMonths(-1).ToString("yyyy-MM");
        return new HrmDashboardDto
        {
            PresentToday = present,
            TotalActiveStaff = totalActive,
            LateArrivalsToday = late,
            OnLeaveToday = onLeave,
            PendingLeavesCount = pendingLeaves,
            AbsentToday = absent,
            LatestPayrollMonth = payrollRow?.Month ?? defaultMonth,
            LatestPayrollStatus = payrollRow?.Status ?? "Draft",
            DepartmentAttendance = deptBars,
            NeedsAttention = attention
        };
    }

    // ---------------- Departments ----------------

    public async Task<List<DepartmentDto>> GetDepartmentsAsync()
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT d.Id, d.[Name], d.Code, d.Description, d.IsActive,
       COUNT(e.Id) AS EmployeeCount
FROM dbo.Departments d
LEFT JOIN dbo.Employees e ON e.DepartmentId = d.Id
GROUP BY d.Id, d.[Name], d.Code, d.Description, d.IsActive
ORDER BY d.[Name];";

        return (await conn.QueryAsync<DepartmentDto>(sql)).ToList();
    }

    public async Task<DepartmentDto> CreateDepartmentAsync(DepartmentUpsertDto dto)
    {
        using var conn = _db.CreateConnection();
        var name = dto.Name.Trim();
        var code = dto.Code.Trim().ToUpperInvariant();

        var exists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Departments WHERE [Name] = @Name OR Code = @Code",
            new { Name = name, Code = code });
        if (exists > 0)
            throw new ConflictException($"Department '{name}' or code '{code}' already exists.");

        var id = await conn.QuerySingleAsync<int>(@"
INSERT INTO dbo.Departments ([Name], Code, Description, IsActive)
OUTPUT INSERTED.Id
VALUES (@Name, @Code, @Description, @IsActive);",
            new { Name = name, Code = code, Description = dto.Description?.Trim(), dto.IsActive });

        return (await GetDepartmentsAsync()).First(d => d.Id == id);
    }

    public async Task<DepartmentDto> UpdateDepartmentAsync(int id, DepartmentUpsertDto dto)
    {
        using var conn = _db.CreateConnection();
        var exists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Departments WHERE Id = @Id", new { Id = id });
        if (exists == 0) throw new NotFoundException($"Department {id} not found.");

        var name = dto.Name.Trim();
        var code = dto.Code.Trim().ToUpperInvariant();
        var dup = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Departments WHERE ([Name] = @Name OR Code = @Code) AND Id <> @Id",
            new { Name = name, Code = code, Id = id });
        if (dup > 0) throw new ConflictException($"Another department already uses '{name}' or '{code}'.");

        await conn.ExecuteAsync(@"
UPDATE dbo.Departments
SET [Name] = @Name, Code = @Code, Description = @Description, IsActive = @IsActive
WHERE Id = @Id;",
            new { Id = id, Name = name, Code = code, Description = dto.Description?.Trim(), dto.IsActive });

        return (await GetDepartmentsAsync()).First(d => d.Id == id);
    }

    public async Task DeleteDepartmentAsync(int id)
    {
        using var conn = _db.CreateConnection();
        var empCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Employees WHERE DepartmentId = @Id", new { Id = id });
        if (empCount > 0) throw new ConflictException("Cannot delete a department that still has assigned employees.");

        var affected = await conn.ExecuteAsync("DELETE FROM dbo.Departments WHERE Id = @Id", new { Id = id });
        if (affected == 0) throw new NotFoundException($"Department {id} not found.");
    }

    // ---------------- Employees & Salary Structure ----------------

    public async Task<PagedResult<EmployeeDto>> GetEmployeesAsync(string? search, int? departmentId, string? status, int page, int pageSize)
    {
        using var conn = _db.CreateConnection();
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var settings = await GetSalarySettingsAsync();
        var where = new StringBuilder(" WHERE 1=1 ");
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(search))
        {
            where.Append(" AND (e.FullName LIKE @Search OR e.EmployeeCode LIKE @Search OR e.Email LIKE @Search OR e.Designation LIKE @Search) ");
            p.Add("Search", $"%{search.Trim()}%");
        }
        if (departmentId.HasValue)
        {
            where.Append(" AND e.DepartmentId = @DepartmentId ");
            p.Add("DepartmentId", departmentId.Value);
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Append(" AND e.[Status] = @Status ");
            p.Add("Status", status.Trim());
        }

        p.Add("Offset", (page - 1) * pageSize);
        p.Add("PageSize", pageSize);

        var sql = $@"
SELECT COUNT(*) FROM dbo.Employees e {where};

SELECT e.Id, e.EmployeeCode, e.UserId, e.DepartmentId, d.[Name] AS DepartmentName, d.Code AS DepartmentCode,
       e.FullName, e.Email, e.Phone, e.Designation, e.EmploymentType, e.Shift, e.JoinDate, e.MonthlyGross, e.[Status]
FROM dbo.Employees e
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
{where}
ORDER BY e.EmployeeCode ASC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

        using var multi = await conn.QueryMultipleAsync(sql, p);
        var total = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<EmployeeDto>()).ToList();
        foreach (var item in items)
            ApplySalaryBreakdown(item, settings);

        return new PagedResult<EmployeeDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<EmployeeDto> GetEmployeeByIdAsync(int id)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT e.Id, e.EmployeeCode, e.UserId, e.DepartmentId, d.[Name] AS DepartmentName, d.Code AS DepartmentCode,
       e.FullName, e.Email, e.Phone, e.Designation, e.EmploymentType, e.Shift, e.JoinDate, e.MonthlyGross, e.[Status]
FROM dbo.Employees e
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE e.Id = @Id;";

        var emp = await conn.QueryFirstOrDefaultAsync<EmployeeDto>(sql, new { Id = id })
            ?? throw new NotFoundException($"Employee {id} not found.");
        ApplySalaryBreakdown(emp, await GetSalarySettingsAsync());
        return emp;
    }

    public async Task<EmployeeDto> CreateEmployeeAsync(EmployeeCreateDto dto)
    {
        if (!ValidEmployeeStatuses.Contains(dto.Status))
            throw new BadRequestException($"Invalid status '{dto.Status}'.");

        using var conn = _db.CreateConnection();
        var deptExists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Departments WHERE Id = @Id", new { Id = dto.DepartmentId });
        if (deptExists == 0) throw new NotFoundException($"Department {dto.DepartmentId} not found.");

        var email = dto.Email.Trim().ToLowerInvariant();
        var emailExists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Employees WHERE LOWER(Email) = @Email", new { Email = email });
        if (emailExists > 0) throw new ConflictException($"An employee with email '{email}' already exists.");

        var userId = dto.UserId ?? await conn.QueryFirstOrDefaultAsync<int?>(
            "SELECT Id FROM dbo.Users WHERE LOWER(Email) = @Email", new { Email = email });

        var lastCode = await conn.QueryFirstOrDefaultAsync<string?>("SELECT TOP 1 EmployeeCode FROM dbo.Employees ORDER BY Id DESC");
        var nextNum = 101;
        if (lastCode is not null && lastCode.StartsWith("E") && int.TryParse(lastCode[1..], out var n))
            nextNum = n + 1;
        var code = $"E{nextNum}";

        var id = await conn.QuerySingleAsync<int>(@"
INSERT INTO dbo.Employees (EmployeeCode, UserId, DepartmentId, FullName, Email, Phone, Designation, EmploymentType, Shift, JoinDate, MonthlyGross, [Status])
OUTPUT INSERTED.Id
VALUES (@EmployeeCode, @UserId, @DepartmentId, @FullName, @Email, @Phone, @Designation, @EmploymentType, @Shift, @JoinDate, @MonthlyGross, @Status);",
            new
            {
                EmployeeCode = code,
                UserId = userId,
                dto.DepartmentId,
                FullName = dto.FullName.Trim(),
                Email = email,
                Phone = dto.Phone?.Trim(),
                Designation = dto.Designation.Trim(),
                EmploymentType = dto.EmploymentType.Trim(),
                Shift = dto.Shift.Trim(),
                JoinDate = dto.JoinDate.Date,
                dto.MonthlyGross,
                Status = ValidEmployeeStatuses.First(s => s.Equals(dto.Status, StringComparison.OrdinalIgnoreCase))
            });

        return await GetEmployeeByIdAsync(id);
    }

    public async Task<EmployeeDto> UpdateEmployeeAsync(int id, EmployeeUpdateDto dto)
    {
        if (!ValidEmployeeStatuses.Contains(dto.Status))
            throw new BadRequestException($"Invalid status '{dto.Status}'.");

        using var conn = _db.CreateConnection();
        var affected = await conn.ExecuteAsync(@"
UPDATE dbo.Employees
SET DepartmentId = @DepartmentId, FullName = @FullName, Phone = @Phone, Designation = @Designation,
    EmploymentType = @EmploymentType, Shift = @Shift, JoinDate = @JoinDate, MonthlyGross = @MonthlyGross,
    [Status] = @Status, UpdatedAt = GETDATE()
WHERE Id = @Id;",
            new
            {
                Id = id,
                dto.DepartmentId,
                FullName = dto.FullName.Trim(),
                Phone = dto.Phone?.Trim(),
                Designation = dto.Designation.Trim(),
                EmploymentType = dto.EmploymentType.Trim(),
                Shift = dto.Shift.Trim(),
                JoinDate = dto.JoinDate.Date,
                dto.MonthlyGross,
                Status = ValidEmployeeStatuses.First(s => s.Equals(dto.Status, StringComparison.OrdinalIgnoreCase))
            });

        if (affected == 0) throw new NotFoundException($"Employee {id} not found.");
        return await GetEmployeeByIdAsync(id);
    }

    public async Task DeleteEmployeeAsync(int id)
    {
        using var conn = _db.CreateConnection();
        var affected = await conn.ExecuteAsync("DELETE FROM dbo.Employees WHERE Id = @Id", new { Id = id });
        if (affected == 0) throw new NotFoundException($"Employee {id} not found.");
    }

    private static void ApplySalaryBreakdown(EmployeeDto e, SalarySettingsDto s)
    {
        e.BasicAmount = Math.Round(e.MonthlyGross * s.BasicPercent / 100m, 0);
        e.HraAmount = Math.Round(e.MonthlyGross * s.HraPercent / 100m, 0);
        e.SpecialAmount = Math.Max(0, e.MonthlyGross - e.BasicAmount - e.HraAmount);
    }

    // ---------------- AI Employee Onboarding ----------------

    public async Task<AiEmployeeExtractionResultDto> ExtractEmployeeFromTextAsync(string text)
    {
        var apiKey = ResolveApiKey();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                var res = await ExtractEmployeeViaAiAsync(apiKey, text: text);
                if (res is not null) return res;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AI employee text extraction failed; falling back to local parser.");
            }
        }

        return new AiEmployeeExtractionResultDto
        {
            Prefill = ParseEmployeeTextLocally(text),
            Source = "LocalParser",
            Message = string.IsNullOrWhiteSpace(apiKey)
                ? "AI key not configured; extracted with the local text parser. Review all fields."
                : "AI service unavailable; extracted with the local text parser. Review all fields."
        };
    }

    public async Task<AiEmployeeExtractionResultDto> ExtractEmployeeFromImageAsync(Stream image, string fileName, string contentType)
    {
        if (image is null || image.Length == 0)
            throw new BadRequestException("No image content received.");
        if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException($"Uploaded file '{fileName}' is not an image.");
        if (image.Length > 8 * 1024 * 1024)
            throw new BadRequestException("Image exceeds the 8 MB limit.");

        var apiKey = ResolveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new AiEmployeeExtractionResultDto
            {
                Source = "None",
                Message = "Image extraction requires an OpenAI/OpenRouter API key. Set OpenAI:ApiKey or paste text instead."
            };
        }

        using var ms = new MemoryStream();
        await image.CopyToAsync(ms);
        var base64 = Convert.ToBase64String(ms.ToArray());

        try
        {
            var res = await ExtractEmployeeViaAiAsync(apiKey, imageBase64: base64, imageMimeType: contentType);
            if (res is not null) return res;
            throw new ExternalServiceException("AI returned an empty employee extraction.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI employee vision extraction failed for {File}.", fileName);
            throw new ExternalServiceException($"Could not read '{fileName}'. Try a clearer image or paste text.");
        }
    }

    private async Task<AiEmployeeExtractionResultDto?> ExtractEmployeeViaAiAsync(
        string apiKey, string? text = null, string? imageBase64 = null, string? imageMimeType = null)
    {
        var model = _config["OpenAI:Model"] ?? "gpt-4o-mini";
        var baseUrl = _config["OpenAI:BaseUrl"] ?? "https://api.openai.com/v1";
        var timeoutSeconds = int.TryParse(_config["OpenAI:TimeoutSeconds"], out var t) ? t : 60;

        var client = _httpClientFactory.CreateClient("openai");
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        object[] userContent = (text is not null, imageBase64 is not null) switch
        {
            (true, false) => new object[] { new { type = "text", text } },
            (false, true) => new object[]
            {
                new { type = "text", text = "Extract hospital staff/employee onboarding details from this ID card, resume, or offer letter image." },
                new { type = "image_url", image_url = new { url = $"data:{imageMimeType};base64,{imageBase64}" } }
            },
            _ => new object[] { new { type = "text", text = text ?? "" } }
        };

        var messages = new object[]
        {
            new
            {
                role = "system",
                content = "You extract hospital employee onboarding fields. Return ONLY a valid JSON object (no markdown) with these keys (null when absent): " +
                          "fullName, email, phone, departmentName (one of Medical|Nursing|Pharmacy|Laboratory|Radiology|Admin|Support), " +
                          "designation, employmentType (\"Full-Time\"|\"Part-Time\"|\"Contract\"), shift (\"Day\"|\"Night\"), " +
                          "joinDate (YYYY-MM-DD), monthlyGross (number in INR)."
            },
            new { role = "user", content = userContent }
        };

        var endpoint = $"{baseUrl.TrimEnd('/')}/chat/completions";
        var raw = await SendChatCompletionAsync(client, endpoint, apiKey, model, messages, useJsonMode: true);
        using var doc = JsonDocument.Parse(raw);
        var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(content)) return null;

        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end <= start) return null;

        using var ex = JsonDocument.Parse(content[start..(end + 1)]);
        var root = ex.RootElement;

        return new AiEmployeeExtractionResultDto
        {
            Prefill = new EmployeePrefillDto
            {
                FullName = GetJsonString(root, "fullName"),
                Email = GetJsonString(root, "email"),
                Phone = GetJsonString(root, "phone"),
                DepartmentName = GetJsonString(root, "departmentName"),
                Designation = GetJsonString(root, "designation"),
                EmploymentType = GetJsonString(root, "employmentType"),
                Shift = GetJsonString(root, "shift"),
                JoinDate = GetJsonDate(root, "joinDate"),
                MonthlyGross = GetJsonDecimal(root, "monthlyGross")
            },
            Source = baseUrl.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase) ? "OpenRouter" : "OpenAI",
            Model = model,
            Message = "Extracted with AI. Review fields before adding the employee."
        };
    }

    private async Task<string> SendChatCompletionAsync(
        HttpClient client, string endpoint, string apiKey, string model, object[] messages, bool useJsonMode)
    {
        object payload = useJsonMode
            ? new { model, response_format = new { type = "json_object" }, temperature = 0, messages }
            : new { model, temperature = 0, messages };

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        if (endpoint.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase))
            req.Headers.TryAddWithoutValidation("X-Title", "MediCarePlus");
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await client.SendAsync(req);
        if (!resp.IsSuccessStatusCode && useJsonMode && (int)resp.StatusCode is 400 or 422)
            return await SendChatCompletionAsync(client, endpoint, apiKey, model, messages, useJsonMode: false);

        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync();
    }

    private string? ResolveApiKey()
    {
        var env = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        return !string.IsNullOrWhiteSpace(env) ? env : _config["OpenAI:ApiKey"];
    }

    private static EmployeePrefillDto ParseEmployeeTextLocally(string text)
    {
        var prefill = new EmployeePrefillDto();

        var nameMatch = Regex.Match(text, @"(?:full\s*name|name)\s*[:\-]\s*([^\n,;]+)", RegexOptions.IgnoreCase);
        if (nameMatch.Success) prefill.FullName = nameMatch.Groups[1].Value.Trim();
        else
        {
            var firstLine = Regex.Split(text.Trim(), @"[\n,;]+").FirstOrDefault()?.Trim();
            if (!string.IsNullOrWhiteSpace(firstLine) && !firstLine.Contains(':') && !firstLine.Any(char.IsDigit))
                prefill.FullName = firstLine;
        }

        var email = Regex.Match(text, @"[\w.+-]+@[\w-]+\.[\w.]{2,}");
        if (email.Success) prefill.Email = email.Value;

        var phone = Regex.Match(text, @"(?:\+?\d{1,3}[\s-]?)?(?:\d{5}[\s-]?\d{5}|\d{10}|\(?\d{3}\)?[\s-]?\d{3}[\s-]?\d{4})");
        if (phone.Success) prefill.Phone = phone.Value.Trim();

        var dept = Regex.Match(text, @"(?:department|dept)\s*[:\-]\s*([^\n,;]+)", RegexOptions.IgnoreCase);
        if (dept.Success) prefill.DepartmentName = dept.Groups[1].Value.Trim();

        var role = Regex.Match(text, @"(?:designation|role|title|position)\s*[:\-]\s*([^\n,;]+)", RegexOptions.IgnoreCase);
        if (role.Success) prefill.Designation = role.Groups[1].Value.Trim();

        if (Regex.IsMatch(text, @"\bnight\b", RegexOptions.IgnoreCase)) prefill.Shift = "Night";
        else if (Regex.IsMatch(text, @"\bday\b", RegexOptions.IgnoreCase)) prefill.Shift = "Day";

        if (Regex.IsMatch(text, @"\bpart[\s-]?time\b", RegexOptions.IgnoreCase)) prefill.EmploymentType = "Part-Time";
        else if (Regex.IsMatch(text, @"\bcontract\b", RegexOptions.IgnoreCase)) prefill.EmploymentType = "Contract";
        else prefill.EmploymentType = "Full-Time";

        var salary = Regex.Match(text, @"(?:salary|gross|ctc|pay)\s*[:\-]?\s*(?:₹|INR|Rs\.?)?\s*([\d,]{4,9})", RegexOptions.IgnoreCase);
        if (salary.Success && decimal.TryParse(salary.Groups[1].Value.Replace(",", ""), out var gross))
            prefill.MonthlyGross = gross;

        var jDate = Regex.Match(text, @"(?:join(?:ing)?\s*date|doj|start\s*date)\s*[:\-]?\s*(\d{4}-\d{2}-\d{2}|\d{1,2}[/\-]\d{1,2}[/\-]\d{2,4})", RegexOptions.IgnoreCase);
        if (jDate.Success && DateTime.TryParse(jDate.Groups[1].Value, out var jd))
            prefill.JoinDate = jd.Date;

        return prefill;
    }

    // ---------------- Attendance Matrix & Regularization ----------------

    public async Task<AttendanceMatrixDto> GetAttendanceMatrixAsync(string month, int? departmentId, string? search)
    {
        var (year, mon) = ParseMonth(month);
        var monthStart = new DateTime(year, mon, 1);
        var daysInMonth = DateTime.DaysInMonth(year, mon);
        var monthEnd = new DateTime(year, mon, daysInMonth);

        using var conn = _db.CreateConnection();
        var empWhere = new StringBuilder(" WHERE e.[Status] <> N'Inactive' ");
        var p = new DynamicParameters();
        p.Add("Start", monthStart);
        p.Add("End", monthEnd);

        if (departmentId.HasValue)
        {
            empWhere.Append(" AND e.DepartmentId = @DepartmentId ");
            p.Add("DepartmentId", departmentId.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            empWhere.Append(" AND (e.FullName LIKE @Search OR e.EmployeeCode LIKE @Search) ");
            p.Add("Search", $"%{search.Trim()}%");
        }

        var sql = $@"
SELECT e.Id AS EmployeeId, e.EmployeeCode, e.FullName AS EmployeeName, d.[Name] AS DepartmentName, e.Shift
FROM dbo.Employees e
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
{empWhere}
ORDER BY e.EmployeeCode ASC;

SELECT a.EmployeeId, DAY(a.[Date]) AS DayNum, a.[Status]
FROM dbo.Attendance a
WHERE a.[Date] BETWEEN @Start AND @End;";

        using var multi = await conn.QueryMultipleAsync(sql, p);
        var employees = (await multi.ReadAsync<AttendanceMatrixRowDto>()).ToList();
        var records = (await multi.ReadAsync<(int EmployeeId, int DayNum, string Status)>()).ToList();

        var lookup = records.ToDictionary(r => (r.EmployeeId, r.DayNum), r => r.Status);
        foreach (var emp in employees)
        {
            for (var day = 1; day <= daysInMonth; day++)
            {
                var dt = new DateTime(year, mon, day);
                if (lookup.TryGetValue((emp.EmployeeId, day), out var code))
                {
                    emp.Days[day] = code;
                }
                else if (dt.DayOfWeek == DayOfWeek.Sunday)
                {
                    emp.Days[day] = "WO";
                }
                else if (mon == 12 && day == 25)
                {
                    emp.Days[day] = "HO";
                }
            }

            emp.PresentCount = emp.Days.Values.Count(v => v == "P" || v == "H");
            emp.LeaveCount = emp.Days.Values.Count(v => v == "L");
            emp.AbsentCount = emp.Days.Values.Count(v => v == "A");
        }

        return new AttendanceMatrixDto
        {
            Month = $"{year:D4}-{mon:D2}",
            DaysInMonth = daysInMonth,
            Rows = employees
        };
    }

    public async Task<AttendanceDto> RegularizeAttendanceAsync(RegularizeAttendanceDto dto, string markedBy)
    {
        if (!ValidAttendanceCodes.Contains(dto.Status))
            throw new BadRequestException($"Invalid attendance code '{dto.Status}'. Allowed: P, H, L, A, WO, HO.");

        using var conn = _db.CreateConnection();
        var empExists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Employees WHERE Id = @Id", new { Id = dto.EmployeeId });
        if (empExists == 0) throw new NotFoundException($"Employee {dto.EmployeeId} not found.");

        var code = dto.Status.Trim().ToUpperInvariant();
        var targetDate = dto.Date.Date;

        var existingId = await conn.QueryFirstOrDefaultAsync<int?>(
            "SELECT Id FROM dbo.Attendance WHERE EmployeeId = @EmployeeId AND [Date] = @Date",
            new { dto.EmployeeId, Date = targetDate });

        int id;
        if (existingId.HasValue)
        {
            id = existingId.Value;
            await conn.ExecuteAsync(@"
UPDATE dbo.Attendance
SET [Status] = @Status, IsLate = 0, Notes = COALESCE(@Notes, Notes), MarkedBy = @MarkedBy
WHERE Id = @Id;",
                new { Id = id, Status = code, Notes = dto.Notes?.Trim(), MarkedBy = markedBy });
        }
        else
        {
            id = await conn.QuerySingleAsync<int>(@"
INSERT INTO dbo.Attendance (EmployeeId, [Date], CheckIn, CheckOut, [Status], Notes, MarkedBy)
OUTPUT INSERTED.Id
VALUES (@EmployeeId, @Date, @CheckIn, @CheckOut, @Status, @Notes, @MarkedBy);",
                new
                {
                    dto.EmployeeId,
                    Date = targetDate,
                    CheckIn = code is "P" or "H" ? targetDate.AddHours(9) : (DateTime?)null,
                    CheckOut = code == "P" ? targetDate.AddHours(18) : (code == "H" ? targetDate.AddHours(13).AddMinutes(30) : (DateTime?)null),
                    Status = code,
                    Notes = dto.Notes?.Trim() ?? "Regularized by Admin",
                    MarkedBy = markedBy
                });
        }

        return await GetAttendanceByIdAsync(id);
    }

    public async Task<string> GetAttendanceCsvTemplateAsync(string month)
    {
        var matrix = await GetAttendanceMatrixAsync(month, null, null);
        var sb = new StringBuilder();
        sb.AppendLine("EmployeeCode,EmployeeName,Date,Status(P|H|L|A|WO|HO),OvertimeHours,Notes");
        var sampleDate = $"{matrix.Month}-01";
        foreach (var r in matrix.Rows)
            sb.AppendLine($"{r.EmployeeCode},\"{r.EmployeeName}\",{sampleDate},P,0,");
        return sb.ToString();
    }

    public async Task<int> ImportAttendanceCsvAsync(Stream csvStream, string markedBy)
    {
        using var reader = new StreamReader(csvStream);
        using var conn = _db.CreateConnection();
        var empByCode = (await conn.QueryAsync<(int Id, string EmployeeCode)>("SELECT Id, EmployeeCode FROM dbo.Employees"))
            .ToDictionary(x => x.EmployeeCode.ToUpperInvariant(), x => x.Id);

        var count = 0;
        string? line;
        var lineNo = 0;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            lineNo++;
            if (lineNo == 1 || string.IsNullOrWhiteSpace(line)) continue;
            var parts = line.Split(',');
            if (parts.Length < 4) continue;

            var code = parts[0].Trim().ToUpperInvariant();
            if (!empByCode.TryGetValue(code, out var empId)) continue;
            if (!DateTime.TryParse(parts[^3].Trim(), out var dt) && !DateTime.TryParse(parts[2].Trim(), out dt)) continue;

            var status = parts.Length >= 4 ? parts[3].Trim().ToUpperInvariant() : "P";
            if (!ValidAttendanceCodes.Contains(status)) continue;

            await RegularizeAttendanceAsync(new RegularizeAttendanceDto
            {
                EmployeeId = empId,
                Date = dt.Date,
                Status = status,
                Notes = "Imported via CSV"
            }, markedBy);
            count++;
        }
        return count;
    }

    private async Task<AttendanceDto> GetAttendanceByIdAsync(int id)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT a.Id, a.EmployeeId, e.EmployeeCode, e.FullName AS EmployeeName, d.[Name] AS DepartmentName,
       a.[Date], a.CheckIn, a.CheckOut, a.[Status], a.IsLate, a.OvertimeHours, a.Notes
FROM dbo.Attendance a
INNER JOIN dbo.Employees e ON e.Id = a.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE a.Id = @Id;";

        return await conn.QueryFirstOrDefaultAsync<AttendanceDto>(sql, new { Id = id })
            ?? throw new NotFoundException($"Attendance record {id} not found.");
    }

    // ---------------- Leave Requests (Auto-sync to Attendance Grid) ----------------

    public async Task<List<LeaveRequestDto>> GetLeavesAsync(string? status, int? employeeId)
    {
        using var conn = _db.CreateConnection();
        var where = new StringBuilder(" WHERE 1=1 ");
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Append(" AND l.[Status] = @Status ");
            p.Add("Status", status.Trim());
        }
        if (employeeId.HasValue)
        {
            where.Append(" AND l.EmployeeId = @EmployeeId ");
            p.Add("EmployeeId", employeeId.Value);
        }

        var sql = $@"
SELECT l.Id, l.EmployeeId, e.EmployeeCode, e.FullName AS EmployeeName, d.[Name] AS DepartmentName,
       l.LeaveType, l.StartDate, l.EndDate, l.TotalDays, l.Reason, l.[Status],
       l.ReviewedBy, l.ReviewedAt, l.ReviewNotes, l.CreatedAt
FROM dbo.LeaveRequests l
INNER JOIN dbo.Employees e ON e.Id = l.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
{where}
ORDER BY CASE WHEN l.[Status] = N'Pending' THEN 0 ELSE 1 END, l.CreatedAt DESC;";

        return (await conn.QueryAsync<LeaveRequestDto>(sql, p)).ToList();
    }

    public async Task<LeaveRequestDto> DecideLeaveAsync(int id, bool approve, string reviewedBy, LeaveDecisionDto? dto)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var leave = await conn.QueryFirstOrDefaultAsync<(int Id, int EmployeeId, string LeaveType, DateTime StartDate, DateTime EndDate, string Status)?>(
            "SELECT Id, EmployeeId, LeaveType, StartDate, EndDate, [Status] FROM dbo.LeaveRequests WHERE Id = @Id",
            new { Id = id }, tx)
            ?? throw new NotFoundException($"Leave request {id} not found.");

        if (!leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            throw new ConflictException($"Leave request {id} is already '{leave.Status}'.");

        if (!approve && string.IsNullOrWhiteSpace(dto?.ReviewNotes))
            throw new BadRequestException("A reason is required when rejecting a leave request.");

        var nextStatus = approve ? "Approved" : "Rejected";
        await conn.ExecuteAsync(@"
UPDATE dbo.LeaveRequests
SET [Status] = @Status, ReviewedBy = @ReviewedBy, ReviewedAt = GETDATE(), ReviewNotes = @ReviewNotes
WHERE Id = @Id;",
            new { Id = id, Status = nextStatus, ReviewedBy = reviewedBy, ReviewNotes = dto?.ReviewNotes?.Trim() }, tx);

        // Approving writes L (paid leave) or A (unpaid -> loss of pay) onto the attendance grid
        if (approve)
        {
            var gridCode = leave.LeaveType.Equals("Unpaid", StringComparison.OrdinalIgnoreCase) ? "A" : "L";
            for (var d = leave.StartDate.Date; d <= leave.EndDate.Date; d = d.AddDays(1))
            {
                await conn.ExecuteAsync(@"
IF EXISTS (SELECT 1 FROM dbo.Attendance WHERE EmployeeId = @EmployeeId AND [Date] = @Date)
    UPDATE dbo.Attendance SET [Status] = @Code, CheckIn = NULL, CheckOut = NULL, IsLate = 0, Notes = @Note, MarkedBy = @By WHERE EmployeeId = @EmployeeId AND [Date] = @Date;
ELSE
    INSERT INTO dbo.Attendance (EmployeeId, [Date], [Status], Notes, MarkedBy) VALUES (@EmployeeId, @Date, @Code, @Note, @By);",
                    new
                    {
                        leave.EmployeeId,
                        Date = d,
                        Code = gridCode,
                        Note = $"Approved {leave.LeaveType} leave",
                        By = reviewedBy
                    }, tx);
            }
        }

        tx.Commit();
        return await GetLeaveByIdAsync(id);
    }

    private async Task<LeaveRequestDto> GetLeaveByIdAsync(int id)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT l.Id, l.EmployeeId, e.EmployeeCode, e.FullName AS EmployeeName, d.[Name] AS DepartmentName,
       l.LeaveType, l.StartDate, l.EndDate, l.TotalDays, l.Reason, l.[Status],
       l.ReviewedBy, l.ReviewedAt, l.ReviewNotes, l.CreatedAt
FROM dbo.LeaveRequests l
INNER JOIN dbo.Employees e ON e.Id = l.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE l.Id = @Id;";

        return await conn.QueryFirstOrDefaultAsync<LeaveRequestDto>(sql, new { Id = id })
            ?? throw new NotFoundException($"Leave request {id} not found.");
    }

    // ---------------- Salary Setup & Payroll Engine ----------------

    public async Task<SalarySettingsDto> GetSalarySettingsAsync()
    {
        using var conn = _db.CreateConnection();
        var row = await conn.QueryFirstOrDefaultAsync<dynamic>("SELECT TOP 1 * FROM dbo.SalarySettings WHERE Id = 1");
        if (row is null) return new SalarySettingsDto();

        var comps = new List<SalaryComponentDto>();
        string? rawJson = row.AdditionalComponents;
        if (!string.IsNullOrWhiteSpace(rawJson))
        {
            try { comps = JsonSerializer.Deserialize<List<SalaryComponentDto>>(rawJson) ?? new(); }
            catch { comps = new(); }
        }

        return new SalarySettingsDto
        {
            BasicPercent = row.BasicPercent,
            HraPercent = row.HraPercent,
            SpecialPercent = row.SpecialPercent,
            OtStartsAfterHours = row.OtStartsAfterHours,
            OtRateMultiplier = row.OtRateMultiplier,
            NightAllowance = row.NightAllowance,
            PfEnabled = row.PfEnabled,
            PfRatePercent = row.PfRatePercent,
            PfCapMonthly = row.PfCapMonthly,
            EsiEnabled = row.EsiEnabled,
            EsiRatePercent = row.EsiRatePercent,
            EsiGrossThreshold = row.EsiGrossThreshold,
            PtEnabled = row.PtEnabled,
            PtAmountMonthly = row.PtAmountMonthly,
            PtEarningsThreshold = row.PtEarningsThreshold,
            TdsEnabled = row.TdsEnabled,
            TdsStandardDeduction = row.TdsStandardDeduction,
            TdsCessPercent = row.TdsCessPercent,
            AdditionalComponents = comps
        };
    }

    public async Task<SalarySettingsDto> UpdateSalarySettingsAsync(SalarySettingsDto dto)
    {
        if (dto.BasicPercent + dto.HraPercent > 100)
            throw new BadRequestException("Basic % + HRA % cannot exceed 100%.");

        dto.SpecialPercent = Math.Max(0, 100 - dto.BasicPercent - dto.HraPercent);
        var compsJson = JsonSerializer.Serialize(dto.AdditionalComponents ?? new());

        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(@"
UPDATE dbo.SalarySettings
SET BasicPercent = @BasicPercent, HraPercent = @HraPercent, SpecialPercent = @SpecialPercent,
    OtStartsAfterHours = @OtStartsAfterHours, OtRateMultiplier = @OtRateMultiplier, NightAllowance = @NightAllowance,
    PfEnabled = @PfEnabled, PfRatePercent = @PfRatePercent, PfCapMonthly = @PfCapMonthly,
    EsiEnabled = @EsiEnabled, EsiRatePercent = @EsiRatePercent, EsiGrossThreshold = @EsiGrossThreshold,
    PtEnabled = @PtEnabled, PtAmountMonthly = @PtAmountMonthly, PtEarningsThreshold = @PtEarningsThreshold,
    TdsEnabled = @TdsEnabled, TdsStandardDeduction = @TdsStandardDeduction, TdsCessPercent = @TdsCessPercent,
    AdditionalComponents = @CompsJson, UpdatedAt = GETDATE()
WHERE Id = 1;",
            new
            {
                dto.BasicPercent, dto.HraPercent, dto.SpecialPercent,
                dto.OtStartsAfterHours, dto.OtRateMultiplier, dto.NightAllowance,
                dto.PfEnabled, dto.PfRatePercent, dto.PfCapMonthly,
                dto.EsiEnabled, dto.EsiRatePercent, dto.EsiGrossThreshold,
                dto.PtEnabled, dto.PtAmountMonthly, dto.PtEarningsThreshold,
                dto.TdsEnabled, dto.TdsStandardDeduction, dto.TdsCessPercent,
                CompsJson = compsJson
            });

        return await GetSalarySettingsAsync();
    }

    public Task<SalarySettingsDto> ResetSalarySettingsAsync() => UpdateSalarySettingsAsync(new SalarySettingsDto());

    public async Task<PayrollRunDto> GetPayrollAsync(string month)
    {
        var (year, mon) = ParseMonth(month);
        var normalizedMonth = $"{year:D4}-{mon:D2}";

        using var conn = _db.CreateConnection();
        var run = await conn.QueryFirstOrDefaultAsync<PayrollRunDto>(
            "SELECT * FROM dbo.PayrollRuns WHERE [Month] = @Month", new { Month = normalizedMonth });

        if (run is null)
            return await ComputePayrollInternalAsync(normalizedMonth, persistAsComputed: false);

        run.Payslips = await GetPayslipsForRunAsync(run.Id);
        return run;
    }

    public Task<PayrollRunDto> ComputePayrollAsync(string month)
    {
        var (year, mon) = ParseMonth(month);
        return ComputePayrollInternalAsync($"{year:D4}-{mon:D2}", persistAsComputed: true);
    }

    private async Task<PayrollRunDto> ComputePayrollInternalAsync(string month, bool persistAsComputed)
    {
        var (year, mon) = ParseMonth(month);
        var daysInMonth = DateTime.DaysInMonth(year, mon);
        var monthStart = new DateTime(year, mon, 1);
        var monthEnd = new DateTime(year, mon, daysInMonth);

        var settings = await GetSalarySettingsAsync();
        using var conn = _db.CreateConnection();

        var existingRun = await conn.QueryFirstOrDefaultAsync<PayrollRunDto>(
            "SELECT * FROM dbo.PayrollRuns WHERE [Month] = @Month", new { Month = month });
        if (existingRun is not null && existingRun.Status is "Approved" or "Disbursed")
            throw new ConflictException($"Payroll for {month} is already {existingRun.Status} and cannot be recomputed.");

        var employees = (await conn.QueryAsync<EmployeeDto>(@"
SELECT e.Id, e.EmployeeCode, e.DepartmentId, d.[Name] AS DepartmentName, e.FullName, e.Designation, e.Shift, e.MonthlyGross
FROM dbo.Employees e
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE e.[Status] <> N'Inactive'
ORDER BY e.EmployeeCode;")).ToList();

        var att = (await conn.QueryAsync<(int EmployeeId, string Status, bool IsLate, decimal OvertimeHours)>(@"
SELECT EmployeeId, [Status], IsLate, OvertimeHours
FROM dbo.Attendance
WHERE [Date] BETWEEN @Start AND @End;", new { Start = monthStart, End = monthEnd })).ToList();

        var attByEmp = att.GroupBy(x => x.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());
        var payslips = new List<PayslipDto>();

        foreach (var emp in employees)
        {
            var rows = attByEmp.GetValueOrDefault(emp.Id) ?? new();
            var absentDays = rows.Count(r => r.Status == "A");
            var halfDays = rows.Count(r => r.Status == "H");
            var lopDays = absentDays + (halfDays * 0.5m);
            var paidDays = Math.Max(0, daysInMonth - lopDays);
            var otHours = rows.Sum(r => r.OvertimeHours);
            var lateCount = rows.Count(r => r.IsLate);
            var nightDays = emp.Shift.Equals("Night", StringComparison.OrdinalIgnoreCase)
                ? rows.Count(r => r.Status is "P" or "H") : 0;

            var proratedGross = Math.Round(emp.MonthlyGross * (paidDays / daysInMonth), 0);
            var basic = Math.Round(proratedGross * settings.BasicPercent / 100m, 0);
            var hra = Math.Round(proratedGross * settings.HraPercent / 100m, 0);
            var special = Math.Max(0, proratedGross - basic - hra);

            var hourlyRate = emp.MonthlyGross / Math.Max(1m, daysInMonth * settings.OtStartsAfterHours);
            var otAmt = Math.Round(otHours * hourlyRate * settings.OtRateMultiplier, 0);
            var nightAmt = Math.Round(nightDays * settings.NightAllowance, 0);
            var grossEarnings = basic + hra + special + otAmt + nightAmt;
            var lopDeduction = Math.Max(0, emp.MonthlyGross - proratedGross);

            var pf = settings.PfEnabled ? Math.Min(Math.Round(basic * settings.PfRatePercent / 100m, 0), settings.PfCapMonthly) : 0;
            var esi = (settings.EsiEnabled && emp.MonthlyGross <= settings.EsiGrossThreshold)
                ? Math.Round(grossEarnings * settings.EsiRatePercent / 100m, 0) : 0;
            var pt = (settings.PtEnabled && grossEarnings > settings.PtEarningsThreshold) ? settings.PtAmountMonthly : 0;
            var tds = settings.TdsEnabled ? ComputeMonthlyTds(grossEarnings, settings.TdsStandardDeduction, settings.TdsCessPercent) : 0;

            var netPay = Math.Max(0, grossEarnings - (pf + esi + pt + tds));
            var flag = lopDays >= 2 ? "High LOP" : (lateCount >= 2 ? "Frequent late" : null);

            payslips.Add(new PayslipDto
            {
                Month = month,
                RunStatus = persistAsComputed ? "Computed" : "Draft",
                EmployeeId = emp.Id,
                EmployeeCode = emp.EmployeeCode,
                EmployeeName = emp.FullName,
                Designation = emp.Designation,
                DepartmentName = emp.DepartmentName,
                PaidDays = paidDays,
                WorkingDays = daysInMonth,
                LopDays = lopDays,
                OvertimeHours = otHours,
                BasicAmount = basic,
                HraAmount = hra,
                SpecialAmount = special,
                OtAmount = otAmt,
                NightAmount = nightAmt,
                GrossEarnings = grossEarnings,
                PfAmount = pf,
                EsiAmount = esi,
                PtAmount = pt,
                TdsAmount = tds,
                LopDeduction = lopDeduction,
                NetPay = netPay,
                Flag = flag
            });
        }

        var totalGross = payslips.Sum(p => p.GrossEarnings);
        var totalDed = payslips.Sum(p => p.TotalDeductions);
        var totalNet = payslips.Sum(p => p.NetPay);
        var totalLopAmt = payslips.Sum(p => p.LopDeduction);
        var totalLopDays = payslips.Sum(p => p.LopDays);

        if (!persistAsComputed)
        {
            return new PayrollRunDto
            {
                Id = existingRun?.Id ?? 0,
                Month = month,
                Status = "Draft",
                TotalGross = totalGross,
                TotalDeductions = totalDed,
                TotalNet = totalNet,
                TotalLopAmount = totalLopAmt,
                TotalLopDays = totalLopDays,
                Payslips = payslips
            };
        }

        conn.Open();
        using var tx = conn.BeginTransaction();
        int runId;
        if (existingRun is null)
        {
            runId = await conn.QuerySingleAsync<int>(@"
INSERT INTO dbo.PayrollRuns ([Month], [Status], TotalGross, TotalDeductions, TotalNet, TotalLopAmount, TotalLopDays, ComputedAt)
OUTPUT INSERTED.Id
VALUES (@Month, N'Computed', @TotalGross, @TotalDeductions, @TotalNet, @TotalLopAmount, @TotalLopDays, GETDATE());",
                new { Month = month, TotalGross = totalGross, TotalDeductions = totalDed, TotalNet = totalNet, TotalLopAmount = totalLopAmt, TotalLopDays = totalLopDays }, tx);
        }
        else
        {
            runId = existingRun.Id;
            await conn.ExecuteAsync(@"
UPDATE dbo.PayrollRuns
SET [Status] = N'Computed', TotalGross = @TotalGross, TotalDeductions = @TotalDeductions,
    TotalNet = @TotalNet, TotalLopAmount = @TotalLopAmount, TotalLopDays = @TotalLopDays, ComputedAt = GETDATE()
WHERE Id = @Id;",
                new { Id = runId, TotalGross = totalGross, TotalDeductions = totalDed, TotalNet = totalNet, TotalLopAmount = totalLopAmt, TotalLopDays = totalLopDays }, tx);
            await conn.ExecuteAsync("DELETE FROM dbo.Payslips WHERE PayrollRunId = @RunId", new { RunId = runId }, tx);
        }

        foreach (var ps in payslips)
        {
            ps.PayrollRunId = runId;
            await conn.ExecuteAsync(@"
INSERT INTO dbo.Payslips
(PayrollRunId, EmployeeId, PaidDays, WorkingDays, LopDays, OvertimeHours, BasicAmount, HraAmount, SpecialAmount,
 OtAmount, NightAmount, GrossEarnings, PfAmount, EsiAmount, PtAmount, TdsAmount, LopDeduction, NetPay, Flag)
VALUES
(@PayrollRunId, @EmployeeId, @PaidDays, @WorkingDays, @LopDays, @OvertimeHours, @BasicAmount, @HraAmount, @SpecialAmount,
 @OtAmount, @NightAmount, @GrossEarnings, @PfAmount, @EsiAmount, @PtAmount, @TdsAmount, @LopDeduction, @NetPay, @Flag);", ps, tx);
        }

        tx.Commit();
        return await GetPayrollAsync(month);
    }

    public async Task<PayrollRunDto> ApprovePayrollAsync(int id, string approvedBy)
    {
        using var conn = _db.CreateConnection();
        var run = await conn.QueryFirstOrDefaultAsync<PayrollRunDto>("SELECT * FROM dbo.PayrollRuns WHERE Id = @Id", new { Id = id })
            ?? throw new NotFoundException($"Payroll run {id} not found.");
        if (run.Status != "Computed")
            throw new ConflictException("Lock attendance and compute payroll before approving.");

        await conn.ExecuteAsync(
            "UPDATE dbo.PayrollRuns SET [Status] = N'Approved', ApprovedBy = @By, ApprovedAt = GETDATE() WHERE Id = @Id",
            new { Id = id, By = approvedBy });
        return await GetPayrollAsync(run.Month);
    }

    public async Task<PayrollRunDto> DisbursePayrollAsync(int id)
    {
        using var conn = _db.CreateConnection();
        var run = await conn.QueryFirstOrDefaultAsync<PayrollRunDto>("SELECT * FROM dbo.PayrollRuns WHERE Id = @Id", new { Id = id })
            ?? throw new NotFoundException($"Payroll run {id} not found.");
        if (run.Status != "Approved")
            throw new ConflictException("Payroll must be Approved before disbursing.");

        await conn.ExecuteAsync(
            "UPDATE dbo.PayrollRuns SET [Status] = N'Disbursed', DisbursedAt = GETDATE() WHERE Id = @Id",
            new { Id = id });
        return await GetPayrollAsync(run.Month);
    }

    public async Task<string> ExportPayrollBankCsvAsync(int id)
    {
        using var conn = _db.CreateConnection();
        var run = await conn.QueryFirstOrDefaultAsync<PayrollRunDto>("SELECT * FROM dbo.PayrollRuns WHERE Id = @Id", new { Id = id })
            ?? throw new NotFoundException($"Payroll run {id} not found.");
        var slips = await GetPayslipsForRunAsync(id);

        var sb = new StringBuilder();
        sb.AppendLine("Month,EmployeeCode,EmployeeName,Department,PaidDays,LOPDays,GrossEarnings,PF,ESI,PT,TDS,NetPay");
        foreach (var s in slips)
            sb.AppendLine($"{run.Month},{s.EmployeeCode},\"{s.EmployeeName}\",\"{s.DepartmentName}\",{s.PaidDays},{s.LopDays},{s.GrossEarnings},{s.PfAmount},{s.EsiAmount},{s.PtAmount},{s.TdsAmount},{s.NetPay}");
        return sb.ToString();
    }

    private async Task<List<PayslipDto>> GetPayslipsForRunAsync(int runId)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT ps.*, pr.[Month], pr.[Status] AS RunStatus,
       e.EmployeeCode, e.FullName AS EmployeeName, e.Designation, d.[Name] AS DepartmentName
FROM dbo.Payslips ps
INNER JOIN dbo.PayrollRuns pr ON pr.Id = ps.PayrollRunId
INNER JOIN dbo.Employees e ON e.Id = ps.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE ps.PayrollRunId = @RunId
ORDER BY e.EmployeeCode;";
        return (await conn.QueryAsync<PayslipDto>(sql, new { RunId = runId })).ToList();
    }

    private static decimal ComputeMonthlyTds(decimal monthlyGross, decimal stdDeduction, decimal cessPercent)
    {
        var annualTaxable = Math.Max(0, (monthlyGross * 12m) - stdDeduction);
        if (annualTaxable <= 700000m) return 0m;

        decimal tax = 0m;
        if (annualTaxable > 400000m) tax += Math.Min(annualTaxable - 400000m, 400000m) * 0.05m;
        if (annualTaxable > 800000m) tax += Math.Min(annualTaxable - 800000m, 400000m) * 0.10m;
        if (annualTaxable > 1200000m) tax += Math.Min(annualTaxable - 1200000m, 400000m) * 0.15m;
        if (annualTaxable > 1600000m) tax += Math.Min(annualTaxable - 1600000m, 400000m) * 0.20m;
        if (annualTaxable > 2000000m) tax += (annualTaxable - 2000000m) * 0.30m;

        tax += tax * (cessPercent / 100m);
        return Math.Round(tax / 12m, 0);
    }

    // ---------------- Staff Self-Service ----------------

    private async Task<EmployeeDto> ResolveSelfEmployeeAsync(int userId, string email)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT TOP 1 e.Id, e.EmployeeCode, e.UserId, e.DepartmentId, d.[Name] AS DepartmentName, d.Code AS DepartmentCode,
       e.FullName, e.Email, e.Phone, e.Designation, e.EmploymentType, e.Shift, e.JoinDate, e.MonthlyGross, e.[Status]
FROM dbo.Employees e
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE e.UserId = @UserId OR LOWER(e.Email) = @Email;";

        var emp = await conn.QueryFirstOrDefaultAsync<EmployeeDto>(sql, new { UserId = userId, Email = email.Trim().ToLowerInvariant() })
            ?? throw new NotFoundException("No employee profile is linked to your account. Ask Admin to add you in HRM.");
        ApplySalaryBreakdown(emp, await GetSalarySettingsAsync());
        return emp;
    }

    public Task<EmployeeDto> GetMyProfileAsync(int userId, string email) => ResolveSelfEmployeeAsync(userId, email);

    public async Task<List<AttendanceDto>> GetMyAttendanceAsync(int userId, string email)
    {
        var me = await ResolveSelfEmployeeAsync(userId, email);
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT a.Id, a.EmployeeId, e.EmployeeCode, e.FullName AS EmployeeName, d.[Name] AS DepartmentName,
       a.[Date], a.CheckIn, a.CheckOut, a.[Status], a.IsLate, a.OvertimeHours, a.Notes
FROM dbo.Attendance a
INNER JOIN dbo.Employees e ON e.Id = a.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE a.EmployeeId = @EmployeeId
ORDER BY a.[Date] DESC;";
        return (await conn.QueryAsync<AttendanceDto>(sql, new { EmployeeId = me.Id })).ToList();
    }

    public async Task<AttendanceDto> CheckInAsync(int userId, string email, ClockActionDto? dto)
    {
        var me = await ResolveSelfEmployeeAsync(userId, email);
        using var conn = _db.CreateConnection();
        var today = DateTime.Today;

        var existing = await conn.QueryFirstOrDefaultAsync<(int Id, DateTime? CheckIn)?>(
            "SELECT Id, CheckIn FROM dbo.Attendance WHERE EmployeeId = @EmployeeId AND [Date] = @Date",
            new { EmployeeId = me.Id, Date = today });

        if (existing is not null && existing.Value.CheckIn.HasValue)
            throw new ConflictException("You have already punched in today.");

        var now = DateTime.Now;
        var isLate = me.Shift.Equals("Day", StringComparison.OrdinalIgnoreCase) && now.TimeOfDay > new TimeSpan(9, 15, 0);
        int id;
        if (existing is not null)
        {
            id = existing.Value.Id;
            await conn.ExecuteAsync(@"
UPDATE dbo.Attendance
SET CheckIn = @Now, [Status] = N'P', IsLate = @IsLate, Notes = COALESCE(@Notes, Notes), MarkedBy = @Email
WHERE Id = @Id;",
                new { Id = id, Now = now, IsLate = isLate, Notes = dto?.Notes?.Trim(), Email = email });
        }
        else
        {
            id = await conn.QuerySingleAsync<int>(@"
INSERT INTO dbo.Attendance (EmployeeId, [Date], CheckIn, [Status], IsLate, Notes, MarkedBy)
OUTPUT INSERTED.Id
VALUES (@EmployeeId, @Date, @Now, N'P', @IsLate, @Notes, @Email);",
                new { EmployeeId = me.Id, Date = today, Now = now, IsLate = isLate, Notes = dto?.Notes?.Trim(), Email = email });
        }

        return await GetAttendanceByIdAsync(id);
    }

    public async Task<AttendanceDto> CheckOutAsync(int userId, string email, ClockActionDto? dto)
    {
        var me = await ResolveSelfEmployeeAsync(userId, email);
        using var conn = _db.CreateConnection();
        var today = DateTime.Today;

        var existing = await conn.QueryFirstOrDefaultAsync<(int Id, DateTime? CheckIn, DateTime? CheckOut)?>(
            "SELECT Id, CheckIn, CheckOut FROM dbo.Attendance WHERE EmployeeId = @EmployeeId AND [Date] = @Date",
            new { EmployeeId = me.Id, Date = today });

        if (existing is null || !existing.Value.CheckIn.HasValue)
            throw new BadRequestException("Please punch in before punching out.");
        if (existing.Value.CheckOut.HasValue)
            throw new ConflictException("You have already punched out today.");

        var now = DateTime.Now;
        var workedHours = (decimal)(now - existing.Value.CheckIn.Value).TotalHours;
        var settings = await GetSalarySettingsAsync();
        var ot = Math.Max(0, Math.Round(workedHours - settings.OtStartsAfterHours, 2));

        await conn.ExecuteAsync(@"
UPDATE dbo.Attendance
SET CheckOut = @Now, OvertimeHours = @Ot, Notes = COALESCE(@Notes, Notes)
WHERE Id = @Id;",
            new { Id = existing.Value.Id, Now = now, Ot = ot, Notes = dto?.Notes?.Trim() });

        return await GetAttendanceByIdAsync(existing.Value.Id);
    }

    public async Task<List<LeaveRequestDto>> GetMyLeavesAsync(int userId, string email)
    {
        var me = await ResolveSelfEmployeeAsync(userId, email);
        return await GetLeavesAsync(status: null, employeeId: me.Id);
    }

    public async Task<LeaveRequestDto> ApplyLeaveAsync(int userId, string email, ApplyLeaveDto dto)
    {
        if (!ValidLeaveTypes.Contains(dto.LeaveType))
            throw new BadRequestException($"Invalid leave type '{dto.LeaveType}'. Allowed: Casual, Sick, Earned, Unpaid, Emergency.");

        var start = dto.StartDate.Date;
        var end = dto.EndDate.Date;
        if (end < start) throw new BadRequestException("End date cannot be earlier than start date.");

        var me = await ResolveSelfEmployeeAsync(userId, email);
        var totalDays = (end - start).Days + 1;
        var leaveType = ValidLeaveTypes.First(t => t.Equals(dto.LeaveType, StringComparison.OrdinalIgnoreCase));

        using var conn = _db.CreateConnection();
        var id = await conn.QuerySingleAsync<int>(@"
INSERT INTO dbo.LeaveRequests (EmployeeId, LeaveType, StartDate, EndDate, TotalDays, Reason, [Status])
OUTPUT INSERTED.Id
VALUES (@EmployeeId, @LeaveType, @StartDate, @EndDate, @TotalDays, @Reason, N'Pending');",
            new { EmployeeId = me.Id, LeaveType = leaveType, StartDate = start, EndDate = end, TotalDays = totalDays, Reason = dto.Reason.Trim() });

        return await GetLeaveByIdAsync(id);
    }

    public async Task<LeaveRequestDto> CancelMyLeaveAsync(int userId, string email, int leaveId)
    {
        var me = await ResolveSelfEmployeeAsync(userId, email);
        using var conn = _db.CreateConnection();

        var leave = await conn.QueryFirstOrDefaultAsync<(int Id, int EmployeeId, string Status)?>(
            "SELECT Id, EmployeeId, [Status] FROM dbo.LeaveRequests WHERE Id = @Id", new { Id = leaveId })
            ?? throw new NotFoundException($"Leave request {leaveId} not found.");

        if (leave.EmployeeId != me.Id) throw new ForbiddenException("You can only cancel your own leave requests.");
        if (!leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            throw new ConflictException($"Cannot cancel a leave request that is already '{leave.Status}'.");

        await conn.ExecuteAsync("UPDATE dbo.LeaveRequests SET [Status] = N'Cancelled' WHERE Id = @Id", new { Id = leaveId });
        return await GetLeaveByIdAsync(leaveId);
    }

    public async Task<List<PayslipDto>> GetMyPayslipsAsync(int userId, string email)
    {
        var me = await ResolveSelfEmployeeAsync(userId, email);
        using var conn = _db.CreateConnection();
        const string sql = @"
SELECT ps.*, pr.[Month], pr.[Status] AS RunStatus,
       e.EmployeeCode, e.FullName AS EmployeeName, e.Designation, d.[Name] AS DepartmentName
FROM dbo.Payslips ps
INNER JOIN dbo.PayrollRuns pr ON pr.Id = ps.PayrollRunId
INNER JOIN dbo.Employees e ON e.Id = ps.EmployeeId
INNER JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE ps.EmployeeId = @EmployeeId AND pr.[Status] IN (N'Approved', N'Disbursed')
ORDER BY pr.[Month] DESC;";
        return (await conn.QueryAsync<PayslipDto>(sql, new { EmployeeId = me.Id })).ToList();
    }

    // ---------------- Helpers ----------------

    private static (int Year, int Month) ParseMonth(string month)
    {
        if (DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return (dt.Year, dt.Month);
        var now = DateTime.Today;
        return (now.Year, now.Month);
    }

    private static string? GetJsonString(JsonElement root, string key) =>
        root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String
            ? (string.IsNullOrWhiteSpace(el.GetString()) ? null : el.GetString()!.Trim())
            : null;

    private static DateTime? GetJsonDate(JsonElement root, string key) =>
        root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String && DateTime.TryParse(el.GetString(), out var d)
            ? d.Date : null;

    private static decimal? GetJsonDecimal(JsonElement root, string key)
    {
        if (!root.TryGetProperty(key, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var dec)) return dec;
        if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString()?.Replace(",", ""), out var s)) return s;
        return null;
    }
}
