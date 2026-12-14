/* ============================================================
   MediCarePlus — 04_stored_procedures.sql
   sp_GetFrontDeskDashboardStats + vw_RecentRegistrations.
   Drop-and-recreate; safe to re-run.
   ============================================================ */
USE MediCarePlusDb;
GO

IF OBJECT_ID(N'dbo.sp_GetFrontDeskDashboardStats', N'P') IS NOT NULL DROP PROCEDURE dbo.sp_GetFrontDeskDashboardStats;
IF OBJECT_ID(N'dbo.vw_RecentRegistrations', N'V') IS NOT NULL DROP VIEW dbo.vw_RecentRegistrations;
GO

/* ------------------------------------------------------------
   Front-desk KPIs as a single result set.
   Status ints: Patients 0=Active 1=Inactive 2=Deceased;
                PreAuths 0=Draft 1=Pending 2=Approved 3=Rejected.
   ------------------------------------------------------------ */
CREATE PROCEDURE dbo.sp_GetFrontDeskDashboardStats
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @TotalPatients INT,
            @ActivePatients INT,
            @RegistrationsToday INT,
            @RegistrationsThisWeek INT,
            @PendingPreAuths INT,
            @ApprovedPreAuths INT,
            @RejectedPreAuths INT,
            @DraftPreAuths INT,
            @PendingPreAuthValue DECIMAL(12,2);

    SELECT @TotalPatients = COUNT(*) FROM dbo.Patients;

    SELECT @ActivePatients = COUNT(*)
    FROM dbo.Patients WHERE [Status] = 0;

    SELECT @RegistrationsToday = COUNT(*)
    FROM dbo.Patients
    WHERE CAST(RegistrationDate AS DATE) = CAST(GETDATE() AS DATE);

    SELECT @RegistrationsThisWeek = COUNT(*)
    FROM dbo.Patients
    WHERE RegistrationDate >= DATEADD(DAY, -(DATEPART(WEEKDAY, GETDATE()) + 5) % 7, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0)));

    SELECT @PendingPreAuths  = SUM(CASE WHEN [Status] = 1 THEN 1 ELSE 0 END),
           @ApprovedPreAuths = SUM(CASE WHEN [Status] = 2 THEN 1 ELSE 0 END),
           @RejectedPreAuths = SUM(CASE WHEN [Status] = 3 THEN 1 ELSE 0 END),
           @DraftPreAuths    = SUM(CASE WHEN [Status] = 0 THEN 1 ELSE 0 END),
           @PendingPreAuthValue = ISNULL(SUM(CASE WHEN [Status] = 1 THEN EstimatedCost ELSE 0 END), 0)
    FROM dbo.PreAuthorizations;

    SELECT
        @TotalPatients          AS TotalPatients,
        @ActivePatients         AS ActivePatients,
        @RegistrationsToday     AS RegistrationsToday,
        @RegistrationsThisWeek  AS RegistrationsThisWeek,
        @PendingPreAuths        AS PendingPreAuths,
        @ApprovedPreAuths       AS ApprovedPreAuths,
        @RejectedPreAuths       AS RejectedPreAuths,
        @DraftPreAuths          AS DraftPreAuths,
        @PendingPreAuthValue    AS PendingPreAuthValue,

        -- Gender split
        (SELECT COUNT(*) FROM dbo.Patients WHERE Gender = 1) AS MaleCount,
        (SELECT COUNT(*) FROM dbo.Patients WHERE Gender = 2) AS FemaleCount,
        (SELECT COUNT(*) FROM dbo.Patients WHERE Gender = 3) AS OtherCount,
        (SELECT COUNT(*) FROM dbo.Patients WHERE Gender = 0) AS UnknownGenderCount;

    -- 7-day registration trend
    SELECT
        d.[Date] AS RegistrationDate,
        COUNT(p.PatientId) AS Registrations
    FROM
        (SELECT CAST(DATEADD(DAY, n, GETDATE()) AS DATE) AS [Date]
         FROM (VALUES (0),(-1),(-2),(-3),(-4),(-5),(-6)) AS X(n)) d
    LEFT JOIN dbo.Patients p
        ON CAST(p.RegistrationDate AS DATE) = d.[Date]
    GROUP BY d.[Date]
    ORDER BY d.[Date];
END
GO

/* ------------------------------------------------------------
   Latest 10 patient registrations with staff context.
   ------------------------------------------------------------ */
CREATE VIEW dbo.vw_RecentRegistrations
AS
SELECT
    p.PatientId,
    p.MRN,
    p.FirstName + N' ' + p.LastName AS FullName,
    p.Phone,
    p.City,
    p.Gender,
    p.RegistrationDate,
    CASE p.[Status]
        WHEN 0 THEN N'Active'
        WHEN 1 THEN N'Inactive'
        WHEN 2 THEN N'Deceased'
    END                          AS StatusName,
    u.FullName                   AS RegisteredByName,
    u.Email                      AS RegisteredByEmail
FROM dbo.Patients p
LEFT JOIN dbo.Users u ON u.Id = p.RegisteredBy;
GO

/* Quick smoke checks (run manually):
   EXEC dbo.sp_GetFrontDeskDashboardStats;
   SELECT TOP 10 * FROM dbo.vw_RecentRegistrations ORDER BY RegistrationDate DESC;
*/
