/* ============================================================
   MediCarePlus — 02_tables.sql
   Tables, primary keys, foreign keys, indexes, defaults,
   check constraints. SQL Server 2019+.
   Drop-and-recreate for a clean dev environment (destructive).
   ============================================================ */
USE MediCarePlusDb;
GO

IF OBJECT_ID(N'dbo.Appointments', N'U') IS NOT NULL DROP TABLE dbo.Appointments;
IF OBJECT_ID(N'dbo.PreAuthorizations', N'U') IS NOT NULL DROP TABLE dbo.PreAuthorizations;
IF OBJECT_ID(N'dbo.DoctorProfiles', N'U') IS NOT NULL DROP TABLE dbo.DoctorProfiles;
IF OBJECT_ID(N'dbo.Patients', N'U') IS NOT NULL DROP TABLE dbo.Patients;
IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL DROP TABLE dbo.Users;
GO

/* ---------- Users ---------- */
CREATE TABLE dbo.Users (
    Id           INT IDENTITY(1,1)   NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    FullName     NVARCHAR(120)       NOT NULL,
    Email        NVARCHAR(256)      NOT NULL,
    PasswordHash NVARCHAR(500)      NOT NULL,        -- BCrypt.Net-Next hash
    [Role]       NVARCHAR(32)        NOT NULL,        -- Admin | Doctor | Patient | FrontDesk
    Phone        NVARCHAR(32)       NULL,
    IsActive     BIT                 NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAt    DATETIME2(0)       NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (GETDATE())
);
GO
CREATE UNIQUE INDEX IX_Users_Email ON dbo.Users (Email);
CREATE INDEX IX_Users_Role ON dbo.Users ([Role]);
ALTER TABLE dbo.Users WITH CHECK
    ADD CONSTRAINT CK_Users_Role CHECK ([Role] IN (N'Admin', N'Doctor', N'Patient', N'FrontDesk'));
GO

/* ---------- Patients ---------- */
CREATE TABLE dbo.Patients (
    PatientId            INT IDENTITY(1001,1) NOT NULL CONSTRAINT PK_Patients PRIMARY KEY,
    MRN                  NVARCHAR(20)  NOT NULL,
    FirstName            NVARCHAR(80)  NOT NULL,
    LastName             NVARCHAR(80)  NOT NULL,
    DOB                  DATE          NOT NULL,
    Age                  INT           NOT NULL CONSTRAINT DF_Patients_Age DEFAULT (0),
    Gender               INT           NOT NULL CONSTRAINT DF_Patients_Gender DEFAULT (0),  -- 0 Unknown,1 Male,2 Female,3 Other
    BloodGroup           NVARCHAR(8)   NULL,
    Phone                NVARCHAR(32)  NULL,
    Email                NVARCHAR(256) NULL,
    Address              NVARCHAR(300) NULL,
    City                 NVARCHAR(80)  NULL,
    [State]              NVARCHAR(80)  NULL,
    Zip                  NVARCHAR(16)  NULL,
    EmergencyContactName  NVARCHAR(120) NULL,
    EmergencyContactPhone NVARCHAR(32) NULL,
    InsuranceProvider    NVARCHAR(160) NULL,
    InsuranceNumber      NVARCHAR(64)  NULL,
    RegisteredBy         INT           NULL,          -- FK Users.Id
    RegistrationDate     DATETIME2(0)  NOT NULL CONSTRAINT DF_Patients_RegistrationDate DEFAULT (GETDATE()),
    [Status]             INT           NOT NULL CONSTRAINT DF_Patients_Status DEFAULT (0),  -- 0 Active,1 Inactive,2 Deceased
    UpdatedAt            DATETIME2(0)  NULL
);
GO
CREATE UNIQUE INDEX IX_Patients_MRN ON dbo.Patients (MRN);
CREATE INDEX IX_Patients_LastName ON dbo.Patients (LastName);
CREATE INDEX IX_Patients_Phone ON dbo.Patients (Phone);
CREATE INDEX IX_Patients_RegistrationDate ON dbo.Patients (RegistrationDate);
ALTER TABLE dbo.Patients WITH CHECK
    ADD CONSTRAINT CK_Patients_Age CHECK (Age >= 0 AND Age <= 130);
ALTER TABLE dbo.Patients ADD CONSTRAINT CK_Patients_Gender
    CHECK ([Gender] IN (0,1,2,3));
ALTER TABLE dbo.Patients ADD CONSTRAINT CK_Patients_Status
    CHECK ([Status] IN (0,1,2));
ALTER TABLE dbo.Patients ADD CONSTRAINT CK_Patients_DOB
    CHECK (DOB >= '1900-01-01' AND DOB <= GETDATE());
ALTER TABLE dbo.Patients WITH CHECK
    ADD CONSTRAINT FK_Patients_RegisteredBy_Users
    FOREIGN KEY (RegisteredBy) REFERENCES dbo.Users (Id) ON DELETE SET NULL;
GO

/* ---------- DoctorProfiles ---------- */
CREATE TABLE dbo.DoctorProfiles (
    Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorProfiles PRIMARY KEY,
    UserId          INT          NOT NULL,              -- FK Users.Id (one-to-one)
    Specialty       NVARCHAR(120) NOT NULL,
    LicenseNumber   NVARCHAR(64)  NOT NULL,
    ConsultationFee DECIMAL(10,2) NOT NULL CONSTRAINT DF_DoctorProfiles_Fee DEFAULT (0)
);
GO
CREATE UNIQUE INDEX IX_DoctorProfiles_UserId ON dbo.DoctorProfiles (UserId);
CREATE UNIQUE INDEX IX_DoctorProfiles_License ON dbo.DoctorProfiles (LicenseNumber);
ALTER TABLE dbo.DoctorProfiles WITH CHECK
    ADD CONSTRAINT CK_DoctorProfiles_Fee CHECK (ConsultationFee >= 0);
ALTER TABLE dbo.DoctorProfiles WITH CHECK
    ADD CONSTRAINT FK_DoctorProfiles_Users
    FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE;
GO

/* ---------- PreAuthorizations ---------- */
CREATE TABLE dbo.PreAuthorizations (
    Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PreAuthorizations PRIMARY KEY,
    PatientId          INT           NOT NULL,              -- FK Patients.PatientId
    InsuranceProvider  NVARCHAR(160) NOT NULL,
    PolicyNumber       NVARCHAR(64)  NULL,
    RequestedProcedure NVARCHAR(200) NOT NULL,
    DiagnosisCode      NVARCHAR(16)  NOT NULL,              -- ICD-10, e.g. M54.5
    EstimatedCost      DECIMAL(12,2) NOT NULL CONSTRAINT DF_PreAuths_Cost DEFAULT (0),
    DoctorName         NVARCHAR(160) NOT NULL,
    RequestDate        DATETIME2(0)  NOT NULL CONSTRAINT DF_PreAuths_RequestDate DEFAULT (GETDATE()),
    [Status]           INT           NOT NULL CONSTRAINT DF_PreAuths_Status DEFAULT (0),  -- 0 Draft,1 Pending,2 Approved,3 Rejected
    Notes              NVARCHAR(1000) NULL,
    DocumentRefs       NVARCHAR(1000) NULL,
    CreatedAt          DATETIME2(0)  NOT NULL CONSTRAINT DF_PreAuths_CreatedAt DEFAULT (GETDATE()),
    DecidedBy          NVARCHAR(256) NULL,
    DecidedAt          DATETIME2(0)  NULL
);
GO
CREATE INDEX IX_PreAuths_PatientId ON dbo.PreAuthorizations (PatientId);
CREATE INDEX IX_PreAuths_Status ON dbo.PreAuthorizations ([Status]);
CREATE INDEX IX_PreAuths_RequestDate ON dbo.PreAuthorizations (RequestDate);
ALTER TABLE dbo.PreAuthorizations WITH CHECK
    ADD CONSTRAINT CK_PreAuths_Status CHECK ([Status] IN (0,1,2,3));
ALTER TABLE dbo.PreAuthorizations WITH CHECK
    ADD CONSTRAINT CK_PreAuths_Cost CHECK (EstimatedCost >= 0);
ALTER TABLE dbo.PreAuthorizations WITH CHECK
    ADD CONSTRAINT FK_PreAuths_Patients
    FOREIGN KEY (PatientId) REFERENCES dbo.Patients (PatientId) ON DELETE CASCADE;
GO

/* ---------- Appointments ---------- */
CREATE TABLE dbo.Appointments (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Appointments PRIMARY KEY,
    PatientId  INT          NOT NULL,                 -- FK Patients.PatientId
    DoctorId   INT          NOT NULL,                 -- FK Users.Id (doctor account)
    [Date]     DATE         NOT NULL,
    TimeSlot   NVARCHAR(20) NOT NULL,                 -- e.g. '09:00-09:30'
    [Status]   INT          NOT NULL CONSTRAINT DF_Appointments_Status DEFAULT (0),  -- 0 Scheduled,1 Completed,2 Cancelled,3 NoShow
    Reason     NVARCHAR(500) NULL,
    CreatedAt  DATETIME2(0) NOT NULL CONSTRAINT DF_Appointments_CreatedAt DEFAULT (GETDATE())
);
GO
CREATE INDEX IX_Appointments_PatientId ON dbo.Appointments (PatientId);
CREATE INDEX IX_Appointments_Doctor_Date ON dbo.Appointments (DoctorId, [Date]);
ALTER TABLE dbo.Appointments WITH CHECK
    ADD CONSTRAINT CK_Appointments_Status CHECK ([Status] IN (0,1,2,3));
ALTER TABLE dbo.Appointments WITH CHECK
    ADD CONSTRAINT FK_Appointments_Patients
    FOREIGN KEY (PatientId) REFERENCES dbo.Patients (PatientId) ON DELETE CASCADE;
ALTER TABLE dbo.Appointments WITH CHECK
    ADD CONSTRAINT FK_Appointments_Doctors_Users
    FOREIGN KEY (DoctorId) REFERENCES dbo.Users (Id) ON DELETE NO ACTION;
GO
