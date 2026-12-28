using Dapper;

namespace Healthcare.Api.Data;

/// <summary>
/// Idempotent Smart Hospital HRMS schema & seed initializer executed via Dapper on startup.
/// Upgrades old basic HRM tables automatically when MonthlyGross is missing.
/// </summary>
public static class HrmDbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("HrmDbInitializer");
        try
        {
            var factory = services.GetRequiredService<IDbConnectionFactory>();
            using var conn = factory.CreateConnection();

            const string upgradeCheck = @"
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'MonthlyGross') IS NULL
BEGIN
    IF OBJECT_ID(N'dbo.Payslips', N'U') IS NOT NULL DROP TABLE dbo.Payslips;
    IF OBJECT_ID(N'dbo.PayrollRuns', N'U') IS NOT NULL DROP TABLE dbo.PayrollRuns;
    IF OBJECT_ID(N'dbo.SalarySettings', N'U') IS NOT NULL DROP TABLE dbo.SalarySettings;
    IF OBJECT_ID(N'dbo.LeaveRequests', N'U') IS NOT NULL DROP TABLE dbo.LeaveRequests;
    IF OBJECT_ID(N'dbo.Attendance', N'U') IS NOT NULL DROP TABLE dbo.Attendance;
    IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL DROP TABLE dbo.Employees;
    IF OBJECT_ID(N'dbo.Departments', N'U') IS NOT NULL DROP TABLE dbo.Departments;
END";
            await conn.ExecuteAsync(upgradeCheck);

            const string ddl = @"
IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
        [Name]      NVARCHAR(100)     NOT NULL,
        Code        NVARCHAR(20)      NOT NULL,
        Description NVARCHAR(300)     NULL,
        IsActive    BIT               NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT (1),
        CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_Departments_CreatedAt DEFAULT (GETDATE())
    );
    CREATE UNIQUE INDEX IX_Departments_Name ON dbo.Departments ([Name]);
    CREATE UNIQUE INDEX IX_Departments_Code ON dbo.Departments (Code);
END

IF OBJECT_ID(N'dbo.Employees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Employees (
        Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employees PRIMARY KEY,
        EmployeeCode   NVARCHAR(20)      NOT NULL,
        UserId         INT               NULL,
        DepartmentId   INT               NOT NULL,
        FullName       NVARCHAR(120)     NOT NULL,
        Email          NVARCHAR(256)     NOT NULL,
        Phone          NVARCHAR(32)      NULL,
        Designation    NVARCHAR(100)     NOT NULL,
        EmploymentType NVARCHAR(30)      NOT NULL CONSTRAINT DF_Employees_Type DEFAULT (N'Full-Time'),
        Shift          NVARCHAR(40)      NOT NULL CONSTRAINT DF_Employees_Shift DEFAULT (N'Day'),
        JoinDate       DATE              NOT NULL,
        MonthlyGross   DECIMAL(12,2)     NOT NULL CONSTRAINT DF_Employees_Gross DEFAULT (35000),
        [Status]       NVARCHAR(20)      NOT NULL CONSTRAINT DF_Employees_Status DEFAULT (N'Active'),
        CreatedAt      DATETIME2(0)      NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT (GETDATE()),
        UpdatedAt      DATETIME2(0)      NULL,
        CONSTRAINT FK_Employees_Departments FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments (Id),
        CONSTRAINT FK_Employees_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE SET NULL,
        CONSTRAINT CK_Employees_Status CHECK ([Status] IN (N'Active', N'OnLeave', N'Inactive')),
        CONSTRAINT CK_Employees_Gross CHECK (MonthlyGross >= 0)
    );
    CREATE UNIQUE INDEX IX_Employees_Code ON dbo.Employees (EmployeeCode);
    CREATE UNIQUE INDEX IX_Employees_Email ON dbo.Employees (Email);
    CREATE INDEX IX_Employees_DepartmentId ON dbo.Employees (DepartmentId);
END

IF OBJECT_ID(N'dbo.Attendance', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Attendance (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Attendance PRIMARY KEY,
        EmployeeId    INT               NOT NULL,
        [Date]        DATE              NOT NULL,
        CheckIn       DATETIME2(0)      NULL,
        CheckOut      DATETIME2(0)      NULL,
        [Status]      NVARCHAR(20)      NOT NULL CONSTRAINT DF_Attendance_Status DEFAULT (N'P'),
        IsLate        BIT               NOT NULL CONSTRAINT DF_Attendance_IsLate DEFAULT (0),
        OvertimeHours DECIMAL(5,2)      NOT NULL CONSTRAINT DF_Attendance_OT DEFAULT (0),
        Notes         NVARCHAR(300)     NULL,
        MarkedBy      NVARCHAR(256)     NULL,
        CreatedAt     DATETIME2(0)      NOT NULL CONSTRAINT DF_Attendance_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_Attendance_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id) ON DELETE CASCADE,
        CONSTRAINT UQ_Attendance_Emp_Date UNIQUE (EmployeeId, [Date]),
        CONSTRAINT CK_Attendance_Status CHECK ([Status] IN (N'P', N'H', N'L', N'A', N'WO', N'HO'))
    );
    CREATE INDEX IX_Attendance_Date ON dbo.Attendance ([Date]);
END

IF OBJECT_ID(N'dbo.LeaveRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LeaveRequests (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LeaveRequests PRIMARY KEY,
        EmployeeId  INT               NOT NULL,
        LeaveType   NVARCHAR(30)      NOT NULL,
        StartDate   DATE              NOT NULL,
        EndDate     DATE              NOT NULL,
        TotalDays   INT               NOT NULL,
        Reason      NVARCHAR(500)     NOT NULL,
        [Status]    NVARCHAR(20)      NOT NULL CONSTRAINT DF_LeaveRequests_Status DEFAULT (N'Pending'),
        ReviewedBy  NVARCHAR(256)     NULL,
        ReviewedAt  DATETIME2(0)      NULL,
        ReviewNotes NVARCHAR(500)     NULL,
        CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_LeaveRequests_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_LeaveRequests_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id) ON DELETE CASCADE,
        CONSTRAINT CK_LeaveRequests_Status CHECK ([Status] IN (N'Pending', N'Approved', N'Rejected', N'Cancelled')),
        CONSTRAINT CK_LeaveRequests_Dates CHECK (EndDate >= StartDate)
    );
    CREATE INDEX IX_LeaveRequests_EmployeeId ON dbo.LeaveRequests (EmployeeId);
    CREATE INDEX IX_LeaveRequests_Status ON dbo.LeaveRequests ([Status]);
END

IF OBJECT_ID(N'dbo.SalarySettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SalarySettings (
        Id                    INT           NOT NULL CONSTRAINT PK_SalarySettings PRIMARY KEY,
        BasicPercent          DECIMAL(5,2)  NOT NULL DEFAULT (50),
        HraPercent            DECIMAL(5,2)  NOT NULL DEFAULT (20),
        SpecialPercent        DECIMAL(5,2)  NOT NULL DEFAULT (30),
        OtStartsAfterHours    DECIMAL(5,2)  NOT NULL DEFAULT (9),
        OtRateMultiplier      DECIMAL(5,2)  NOT NULL DEFAULT (2),
        NightAllowance        DECIMAL(10,2) NOT NULL DEFAULT (300),
        PfEnabled             BIT           NOT NULL DEFAULT (1),
        PfRatePercent         DECIMAL(5,2)  NOT NULL DEFAULT (12),
        PfCapMonthly          DECIMAL(10,2) NOT NULL DEFAULT (1800),
        EsiEnabled            BIT           NOT NULL DEFAULT (1),
        EsiRatePercent        DECIMAL(5,2)  NOT NULL DEFAULT (0.75),
        EsiGrossThreshold     DECIMAL(10,2) NOT NULL DEFAULT (21000),
        PtEnabled             BIT           NOT NULL DEFAULT (1),
        PtAmountMonthly       DECIMAL(10,2) NOT NULL DEFAULT (200),
        PtEarningsThreshold   DECIMAL(10,2) NOT NULL DEFAULT (15000),
        TdsEnabled            BIT           NOT NULL DEFAULT (1),
        TdsStandardDeduction  DECIMAL(12,2) NOT NULL DEFAULT (75000),
        TdsCessPercent        DECIMAL(5,2)  NOT NULL DEFAULT (4),
        AdditionalComponents  NVARCHAR(MAX) NULL,
        UpdatedAt             DATETIME2(0)  NOT NULL DEFAULT (GETDATE())
    );
END

IF OBJECT_ID(N'dbo.PayrollRuns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollRuns (
        Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollRuns PRIMARY KEY,
        [Month]         NVARCHAR(7)       NOT NULL,
        [Status]        NVARCHAR(30)      NOT NULL CONSTRAINT DF_PayrollRuns_Status DEFAULT (N'Draft'),
        TotalGross      DECIMAL(14,2)     NOT NULL DEFAULT (0),
        TotalDeductions DECIMAL(14,2)     NOT NULL DEFAULT (0),
        TotalNet        DECIMAL(14,2)     NOT NULL DEFAULT (0),
        TotalLopAmount  DECIMAL(14,2)     NOT NULL DEFAULT (0),
        TotalLopDays    DECIMAL(6,2)      NOT NULL DEFAULT (0),
        ComputedAt      DATETIME2(0)      NULL,
        ApprovedBy      NVARCHAR(256)     NULL,
        ApprovedAt      DATETIME2(0)      NULL,
        DisbursedAt     DATETIME2(0)      NULL,
        CreatedAt       DATETIME2(0)      NOT NULL DEFAULT (GETDATE())
    );
    CREATE UNIQUE INDEX IX_PayrollRuns_Month ON dbo.PayrollRuns ([Month]);
END

IF OBJECT_ID(N'dbo.Payslips', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payslips (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payslips PRIMARY KEY,
        PayrollRunId  INT               NOT NULL,
        EmployeeId    INT               NOT NULL,
        PaidDays      DECIMAL(5,2)      NOT NULL,
        WorkingDays   INT               NOT NULL,
        LopDays       DECIMAL(5,2)      NOT NULL,
        OvertimeHours DECIMAL(6,2)      NOT NULL DEFAULT (0),
        BasicAmount   DECIMAL(12,2)     NOT NULL,
        HraAmount     DECIMAL(12,2)     NOT NULL,
        SpecialAmount DECIMAL(12,2)     NOT NULL,
        OtAmount      DECIMAL(12,2)     NOT NULL DEFAULT (0),
        NightAmount   DECIMAL(12,2)     NOT NULL DEFAULT (0),
        GrossEarnings DECIMAL(12,2)     NOT NULL,
        PfAmount      DECIMAL(12,2)     NOT NULL DEFAULT (0),
        EsiAmount     DECIMAL(12,2)     NOT NULL DEFAULT (0),
        PtAmount      DECIMAL(12,2)     NOT NULL DEFAULT (0),
        TdsAmount     DECIMAL(12,2)     NOT NULL DEFAULT (0),
        LopDeduction  DECIMAL(12,2)     NOT NULL DEFAULT (0),
        NetPay        DECIMAL(12,2)     NOT NULL,
        Flag          NVARCHAR(60)      NULL,
        CONSTRAINT FK_Payslips_PayrollRuns FOREIGN KEY (PayrollRunId) REFERENCES dbo.PayrollRuns (Id) ON DELETE CASCADE,
        CONSTRAINT FK_Payslips_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX IX_Payslips_Run_Emp ON dbo.Payslips (PayrollRunId, EmployeeId);
END";
            await conn.ExecuteAsync(ddl);

            // Seed SalarySettings default row
            var settingsCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.SalarySettings");
            if (settingsCount == 0)
            {
                await conn.ExecuteAsync(@"
INSERT INTO dbo.SalarySettings
(Id, BasicPercent, HraPercent, SpecialPercent, OtStartsAfterHours, OtRateMultiplier, NightAllowance,
 PfEnabled, PfRatePercent, PfCapMonthly, EsiEnabled, EsiRatePercent, EsiGrossThreshold,
 PtEnabled, PtAmountMonthly, PtEarningsThreshold, TdsEnabled, TdsStandardDeduction, TdsCessPercent, AdditionalComponents)
VALUES (1, 50, 20, 30, 9, 2, 300, 1, 12, 1800, 1, 0.75, 21000, 1, 200, 15000, 1, 75000, 4, N'[]');");
            }

            // Seed Departments
            var deptCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Departments");
            if (deptCount == 0)
            {
                await conn.ExecuteAsync(@"
INSERT INTO dbo.Departments ([Name], Code, Description) VALUES
(N'Medical',    N'MED',  N'Consultants, residents, and inpatient physicians'),
(N'Nursing',    N'NRS',  N'Ward nursing and emergency care'),
(N'Pharmacy',   N'PHM',  N'Inpatient and outpatient dispensary'),
(N'Laboratory', N'LAB',  N'Pathology and clinical diagnostics'),
(N'Radiology',  N'RAD',  N'MRI, CT, X-Ray imaging'),
(N'Admin',      N'ADM',  N'Hospital operations, HR, and front desk'),
(N'Support',    N'SUP',  N'Ward attendants and housekeeping');");
            }

            // Seed Employees
            var empCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Employees");
            if (empCount == 0)
            {
                var depts = (await conn.QueryAsync<(int Id, string Code)>("SELECT Id, Code FROM dbo.Departments"))
                    .ToDictionary(x => x.Code, x => x.Id);
                var users = (await conn.QueryAsync<(int Id, string Email)>("SELECT Id, Email FROM dbo.Users"))
                    .ToDictionary(x => x.Email.ToLowerInvariant(), x => x.Id);

                int? UserFor(string email) => users.TryGetValue(email, out var id) ? id : null;
                var today = DateTime.Today;

                await conn.ExecuteAsync(@"
INSERT INTO dbo.Employees (EmployeeCode, UserId, DepartmentId, FullName, Email, Phone, Designation, EmploymentType, Shift, JoinDate, MonthlyGross, [Status]) VALUES
(N'E101', @AdminUid, @Adm, N'Dr. Anita Sharma',  N'admin@medicareplus.com',      N'+91-98100-10101', N'HR Admin / Consultant', N'Full-Time', N'Day',   @J1, 185000, N'Active'),
(N'E102', @DocUid,   @Med, N'Dr. Sarah Chen',    N'doctor@medicareplus.com',     N'+91-98100-10102', N'Senior Consultant',     N'Full-Time', N'Day',   @J2, 165000, N'Active'),
(N'E103', @FdUid,    @Adm, N'Ravi Kumar',        N'frontdesk@medicareplus.com',  N'+91-98100-10103', N'Front Desk Lead',       N'Full-Time', N'Day',   @J3,  48000, N'Active'),
(N'E104', NULL,      @Med, N'Dr. Vikram Rao',    N'vikram.rao@medicareplus.com', N'+91-98100-10104', N'Resident',              N'Full-Time', N'Night', @J4,  95000, N'Active'),
(N'E105', NULL,      @Nrs, N'Priya Nair',        N'priya.nair@medicareplus.com', N'+91-98100-10105', N'Head Nurse',            N'Full-Time', N'Day',   @J5,  52000, N'Active'),
(N'E106', NULL,      @Nrs, N'Rahul Verma',       N'rahul.verma@medicareplus.com',N'+91-98100-10106', N'Staff Nurse',           N'Full-Time', N'Night', @J5,  38000, N'Active'),
(N'E107', NULL,      @Nrs, N'Sunita Devi',       N'sunita.devi@medicareplus.com',N'+91-98100-10107', N'Staff Nurse',           N'Full-Time', N'Day',   @J6,  36000, N'Active'),
(N'E108', NULL,      @Phm, N'Mohit Jain',        N'mohit.jain@medicareplus.com', N'+91-98100-10108', N'Pharmacist',            N'Full-Time', N'Day',   @J6,  42000, N'Active'),
(N'E109', NULL,      @Lab, N'Neha Kapoor',       N'neha.kapoor@medicareplus.com',N'+91-98100-10109', N'Lab Technician',        N'Full-Time', N'Day',   @J6,  34000, N'Active'),
(N'E110', NULL,      @Rad, N'Arjun Mehta',       N'arjun.mehta@medicareplus.com',N'+91-98100-10110', N'Radiographer',          N'Full-Time', N'Night', @J7,  46000, N'Active'),
(N'E111', NULL,      @Sup, N'Ramesh Kumar',      N'ramesh.k@medicareplus.com',   N'+91-98100-10111', N'Ward Attendant',        N'Full-Time', N'Night', @J7,  19500, N'Active'),
(N'E112', NULL,      @Sup, N'Geeta Pandey',      N'geeta.p@medicareplus.com',    N'+91-98100-10112', N'Housekeeping',          N'Full-Time', N'Day',   @J7,  16500, N'Active');",
                    new
                    {
                        AdminUid = UserFor("admin@medicareplus.com"),
                        DocUid = UserFor("doctor@medicareplus.com"),
                        FdUid = UserFor("frontdesk@medicareplus.com"),
                        Med = depts["MED"],
                        Nrs = depts["NRS"],
                        Phm = depts["PHM"],
                        Lab = depts["LAB"],
                        Rad = depts["RAD"],
                        Adm = depts["ADM"],
                        Sup = depts["SUP"],
                        J1 = today.AddYears(-4),
                        J2 = today.AddYears(-3),
                        J3 = today.AddYears(-2),
                        J4 = today.AddYears(-1),
                        J5 = today.AddMonths(-14),
                        J6 = today.AddMonths(-8),
                        J7 = today.AddMonths(-4)
                    });

                var emps = (await conn.QueryAsync<(int Id, string EmployeeCode)>("SELECT Id, EmployeeCode FROM dbo.Employees"))
                    .ToList();

                // Seed current month attendance up to today + previous month sample for Payroll
                var monthStart = new DateTime(today.Year, today.Month, 1);
                var prevMonthStart = monthStart.AddMonths(-1);
                var attRows = new List<object>();

                void AddMonthSample(DateTime start, DateTime endInclusive, bool includeTodaySpecial)
                {
                    for (var d = start; d <= endInclusive; d = d.AddDays(1))
                    {
                        var isSun = d.DayOfWeek == DayOfWeek.Sunday;
                        foreach (var (empId, code) in emps)
                        {
                            if (isSun)
                            {
                                attRows.Add(new { EmployeeId = empId, Date = d, CheckIn = (DateTime?)null, CheckOut = (DateTime?)null, Status = "WO", IsLate = false, OvertimeHours = 0m, Notes = "Weekly off", MarkedBy = "system" });
                                continue;
                            }

                            var status = "P";
                            var isLate = false;
                            decimal ot = 0m;
                            DateTime? cin = d.AddHours(9);
                            DateTime? cout = d.AddHours(18);

                            if (includeTodaySpecial && d == today)
                            {
                                // Leave today un-punched for the 3 demo logins (E101 Admin, E102 Doctor, E103 FrontDesk)
                                // so users can test Punch In / Punch Out live.
                                if (code is "E101" or "E102" or "E103") continue;
                                if (code == "E106") { status = "A"; cin = null; cout = null; } // Rahul absent today
                                else if (code == "E109") { status = "L"; cin = null; cout = null; } // Neha on leave
                                else if (code == "E110") { isLate = true; cin = d.AddHours(9).AddMinutes(47); }
                            }
                            else
                            {
                                if (code == "E105" && d.Day == 3) { status = "A"; cin = null; cout = null; }
                                if (code == "E107" && d.Day == 5) { status = "L"; cin = null; cout = null; }
                                if (code == "E108" && d.Day == 4) { status = "H"; cout = d.AddHours(13).AddMinutes(30); }
                                if (code == "E110" && d.Day % 4 == 0) { ot = 2.0m; }
                            }

                            attRows.Add(new { EmployeeId = empId, Date = d, CheckIn = cin, CheckOut = cout, Status = status, IsLate = isLate, OvertimeHours = ot, Notes = (string?)null, MarkedBy = "system" });
                        }
                    }
                }

                AddMonthSample(prevMonthStart, monthStart.AddDays(-1), false);
                AddMonthSample(monthStart, today, true);

                await conn.ExecuteAsync(@"
INSERT INTO dbo.Attendance (EmployeeId, [Date], CheckIn, CheckOut, [Status], IsLate, OvertimeHours, Notes, MarkedBy)
VALUES (@EmployeeId, @Date, @CheckIn, @CheckOut, @Status, @IsLate, @OvertimeHours, @Notes, @MarkedBy);", attRows);

                var empByCode = emps.ToDictionary(x => x.EmployeeCode, x => x.Id);
                await conn.ExecuteAsync(@"
INSERT INTO dbo.LeaveRequests (EmployeeId, LeaveType, StartDate, EndDate, TotalDays, Reason, [Status], ReviewedBy, ReviewedAt, ReviewNotes) VALUES
(@E106, N'Sick',   @D1a, @D1b, 2, N'Fever and rest advised',       N'Pending',  NULL, NULL, NULL),
(@E108, N'Casual', @D2a, @D2a, 1, N'Family function',              N'Pending',  NULL, NULL, NULL),
(@E112, N'Unpaid', @D3a, @D3b, 3, N'Village visit',                N'Pending',  NULL, NULL, NULL),
(@E103, N'Earned', @D4a, @D4b, 2, N'Personal travel',              N'Pending',  NULL, NULL, NULL),
(@E109, N'Casual', @Today, @Today, 1, N'Personal work',            N'Approved', N'admin@medicareplus.com', @Today, N'Approved; shift covered.');",
                    new
                    {
                        E106 = empByCode["E106"],
                        E108 = empByCode["E108"],
                        E112 = empByCode["E112"],
                        E103 = empByCode["E103"],
                        E109 = empByCode["E109"],
                        D1a = today.AddDays(2),
                        D1b = today.AddDays(3),
                        D2a = today.AddDays(5),
                        D3a = today.AddDays(7),
                        D3b = today.AddDays(9),
                        D4a = today.AddDays(12),
                        D4b = today.AddDays(13),
                        Today = today
                    });

                logger.LogInformation("Smart Hospital HRMS seed complete: 7 departments, 12 employees, attendance & leave records.");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "HRM DB initialization failed.");
            throw;
        }
    }
}
