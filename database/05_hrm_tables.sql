USE MediCarePlusDb;
GO

IF OBJECT_ID(N'dbo.Payslips', N'U') IS NOT NULL DROP TABLE dbo.Payslips;
IF OBJECT_ID(N'dbo.PayrollRuns', N'U') IS NOT NULL DROP TABLE dbo.PayrollRuns;
IF OBJECT_ID(N'dbo.SalarySettings', N'U') IS NOT NULL DROP TABLE dbo.SalarySettings;
IF OBJECT_ID(N'dbo.LeaveRequests', N'U') IS NOT NULL DROP TABLE dbo.LeaveRequests;
IF OBJECT_ID(N'dbo.Attendance', N'U') IS NOT NULL DROP TABLE dbo.Attendance;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL DROP TABLE dbo.Employees;
IF OBJECT_ID(N'dbo.Departments', N'U') IS NOT NULL DROP TABLE dbo.Departments;
GO

/* ---------- Departments ---------- */
CREATE TABLE dbo.Departments (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
    [Name]      NVARCHAR(100)     NOT NULL,
    Code        NVARCHAR(20)      NOT NULL,
    Description NVARCHAR(300)     NULL,
    IsActive    BIT               NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT (1),
    CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_Departments_CreatedAt DEFAULT (GETDATE())
);
GO
CREATE UNIQUE INDEX IX_Departments_Name ON dbo.Departments ([Name]);
CREATE UNIQUE INDEX IX_Departments_Code ON dbo.Departments (Code);
GO

/* ---------- Employees ---------- */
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
GO
CREATE UNIQUE INDEX IX_Employees_Code ON dbo.Employees (EmployeeCode);
CREATE UNIQUE INDEX IX_Employees_Email ON dbo.Employees (Email);
CREATE INDEX IX_Employees_DepartmentId ON dbo.Employees (DepartmentId);
GO

/* ---------- Attendance ---------- */
CREATE TABLE dbo.Attendance (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Attendance PRIMARY KEY,
    EmployeeId    INT               NOT NULL,
    [Date]        DATE              NOT NULL,
    CheckIn       DATETIME2(0)      NULL,
    CheckOut      DATETIME2(0)      NULL,
    [Status]      NVARCHAR(20)      NOT NULL CONSTRAINT DF_Attendance_Status DEFAULT (N'P'), -- P, H, L, A, WO, HO
    IsLate        BIT               NOT NULL CONSTRAINT DF_Attendance_IsLate DEFAULT (0),
    OvertimeHours DECIMAL(5,2)      NOT NULL CONSTRAINT DF_Attendance_OT DEFAULT (0),
    Notes         NVARCHAR(300)     NULL,
    MarkedBy      NVARCHAR(256)     NULL,
    CreatedAt     DATETIME2(0)      NOT NULL CONSTRAINT DF_Attendance_CreatedAt DEFAULT (GETDATE()),
    CONSTRAINT FK_Attendance_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id) ON DELETE CASCADE,
    CONSTRAINT UQ_Attendance_Emp_Date UNIQUE (EmployeeId, [Date]),
    CONSTRAINT CK_Attendance_Status CHECK ([Status] IN (N'P', N'H', N'L', N'A', N'WO', N'HO'))
);
GO
CREATE INDEX IX_Attendance_Date ON dbo.Attendance ([Date]);
GO

/* ---------- LeaveRequests ---------- */
CREATE TABLE dbo.LeaveRequests (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LeaveRequests PRIMARY KEY,
    EmployeeId  INT               NOT NULL,
    LeaveType   NVARCHAR(30)      NOT NULL, -- Casual, Sick, Earned, Unpaid, Emergency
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
GO
CREATE INDEX IX_LeaveRequests_EmployeeId ON dbo.LeaveRequests (EmployeeId);
CREATE INDEX IX_LeaveRequests_Status ON dbo.LeaveRequests ([Status]);
GO

/* ---------- SalarySettings ---------- */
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
    AdditionalComponents  NVARCHAR(MAX) NULL, -- JSON array of extra components
    UpdatedAt             DATETIME2(0)  NOT NULL DEFAULT (GETDATE())
);
GO

/* ---------- PayrollRuns ---------- */
CREATE TABLE dbo.PayrollRuns (
    Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollRuns PRIMARY KEY,
    [Month]        NVARCHAR(7)       NOT NULL, -- YYYY-MM
    [Status]       NVARCHAR(30)      NOT NULL CONSTRAINT DF_PayrollRuns_Status DEFAULT (N'Draft'), -- Draft, Computed, Approved, Disbursed
    TotalGross     DECIMAL(14,2)     NOT NULL DEFAULT (0),
    TotalDeductions DECIMAL(14,2)    NOT NULL DEFAULT (0),
    TotalNet       DECIMAL(14,2)     NOT NULL DEFAULT (0),
    TotalLopAmount DECIMAL(14,2)     NOT NULL DEFAULT (0),
    TotalLopDays   DECIMAL(6,2)      NOT NULL DEFAULT (0),
    ComputedAt     DATETIME2(0)      NULL,
    ApprovedBy     NVARCHAR(256)     NULL,
    ApprovedAt     DATETIME2(0)      NULL,
    DisbursedAt    DATETIME2(0)      NULL,
    CreatedAt      DATETIME2(0)      NOT NULL DEFAULT (GETDATE())
);
GO
CREATE UNIQUE INDEX IX_PayrollRuns_Month ON dbo.PayrollRuns ([Month]);
GO

/* ---------- Payslips ---------- */
CREATE TABLE dbo.Payslips (
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payslips PRIMARY KEY,
    PayrollRunId INT               NOT NULL,
    EmployeeId   INT               NOT NULL,
    PaidDays     DECIMAL(5,2)      NOT NULL,
    WorkingDays  INT               NOT NULL,
    LopDays      DECIMAL(5,2)      NOT NULL,
    OvertimeHours DECIMAL(6,2)     NOT NULL DEFAULT (0),
    BasicAmount  DECIMAL(12,2)     NOT NULL,
    HraAmount    DECIMAL(12,2)     NOT NULL,
    SpecialAmount DECIMAL(12,2)    NOT NULL,
    OtAmount     DECIMAL(12,2)     NOT NULL DEFAULT (0),
    NightAmount  DECIMAL(12,2)     NOT NULL DEFAULT (0),
    GrossEarnings DECIMAL(12,2)    NOT NULL,
    PfAmount     DECIMAL(12,2)     NOT NULL DEFAULT (0),
    EsiAmount    DECIMAL(12,2)     NOT NULL DEFAULT (0),
    PtAmount     DECIMAL(12,2)     NOT NULL DEFAULT (0),
    TdsAmount    DECIMAL(12,2)     NOT NULL DEFAULT (0),
    LopDeduction DECIMAL(12,2)     NOT NULL DEFAULT (0),
    NetPay       DECIMAL(12,2)     NOT NULL,
    Flag         NVARCHAR(60)      NULL,
    CONSTRAINT FK_Payslips_PayrollRuns FOREIGN KEY (PayrollRunId) REFERENCES dbo.PayrollRuns (Id) ON DELETE CASCADE,
    CONSTRAINT FK_Payslips_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id) ON DELETE CASCADE
);
GO
CREATE UNIQUE INDEX IX_Payslips_Run_Emp ON dbo.Payslips (PayrollRunId, EmployeeId);
GO
